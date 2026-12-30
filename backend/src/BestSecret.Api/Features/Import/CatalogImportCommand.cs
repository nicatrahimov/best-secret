using System.Collections.Immutable;
using System.Text.Json;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Categories.Commands;
using BestSecret.Categories.Models;
using BestSecret.Common.Exceptions;
using BestSecret.Common.Text;
using BestSecret.Products.Commands;
using BestSecret.Products.Models;
using BestSecret.Products.Queries;
using BestSecret.Sql.Migrations;

namespace BestSecret.Api.Features.Import;

internal sealed class CatalogImportCommand(
    IImportFile file,
    IImportCatalogQuery catalogQuery,
    IDatabaseMigrator migrator,
    ISlugGenerator slugs,
    ICreateCategoryValidator categoryValidator,
    ICreateCategoryCommand createCategory,
    ISaveProductValidator productValidator,
    IGetAdminProductQuery adminProductQuery,
    ISaveProductCommand saveProduct,
    IImportProductMapper mapper,
    IImportImageAddressPolicy imagePolicy,
    IImportImageDownloader downloader,
    IImportProductIdentity identity,
    IImportImageVerifier? imageVerifier = null,
    IBirMarketSyncProgress? progress = null) : ICatalogImportCommand
{
    public async Task<ImportReport> ExecuteAsync(string path, bool dryRun, CancellationToken cancellationToken, bool onlyNew = false)
    {
        var input = await file.ReadAsync(path, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (!dryRun)
        {
            migrator.Migrate();
        }
        return await ImportAsync(input, dryRun, onlyNew, false, cancellationToken);
    }

    public Task<ImportReport> ExecuteAsync(CatalogFile catalog, CancellationToken cancellationToken) =>
        ImportAsync(new ImportInput(catalog, []), false, true, true, cancellationToken);

    private async Task<ImportReport> ImportAsync(ImportInput input, bool dryRun, bool onlyNew, bool automatic, CancellationToken cancellationToken)
    {
        var state = await catalogQuery.QueryAsync();
        var results = input.Errors.ToBuilder();
        var duplicateCategories = input.Catalog.Categories.GroupBy(entry => CategoryKey(entry.Key))
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        foreach (var entry in input.Catalog.Categories.OrderBy(entry => !string.IsNullOrWhiteSpace(entry.ParentKey)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(await ImportCategoryAsync(entry, state, duplicateCategories, dryRun));
        }

        var duplicateProducts = input.Catalog.Products.GroupBy(entry => entry.ExternalRef?.Trim() ?? string.Empty, StringComparer.Ordinal)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var references = new HashSet<string>(state.Products.Keys, StringComparer.Ordinal);
        var names = state.ExistingProducts.SelectMany(product => identity.Keys(product.Brand, product.NameAz, product.NameEn))
            .ToHashSet(StringComparer.Ordinal);
        var processed = 0;
        if (automatic) progress?.Report("import", 0, input.Catalog.Products.Count);
        foreach (var entry in input.Catalog.Products)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reference = entry.ExternalRef?.Trim() ?? string.Empty;
            var keys = onlyNew ? identity.Keys(entry.Brand, entry.NameAz, entry.NameEn) : [];
            // In-memory sync fetches existing references only when a repair is needed. Manual products are never overwritten.
            var repair = automatic && reference.StartsWith("birmarket:", StringComparison.Ordinal) && state.Products.ContainsKey(reference);
            if (onlyNew && !repair && (references.Contains(reference) || keys.Any(names.Contains)))
            {
                results.Add(new ImportItemResult("product", reference, "skipped", false, ["Product already exists (external reference or normalized brand/name)."]));
                if (automatic) progress?.Report("import", ++processed, input.Catalog.Products.Count);
                continue;
            }

            var result = await ImportProductAsync(entry, state, onlyNew ? new HashSet<string>(StringComparer.Ordinal) : duplicateProducts, dryRun, automatic, cancellationToken);
            results.Add(result);
            if (automatic) progress?.Report("import", ++processed, input.Catalog.Products.Count);
            if (onlyNew && result.Status == "created")
            {
                references.Add(reference);
                names.UnionWith(keys);
            }
        }

        return new ImportReport(dryRun, results.ToImmutable());
    }

    private async Task<ImportItemResult> ImportCategoryAsync(
        CategoryEntry entry, ImportCatalogState state, IReadOnlySet<string> duplicates, bool dryRun)
    {
        var key = CategoryKey(entry.Key);
        if (key.Length == 0 || duplicates.Contains(key))
        {
            return new ImportItemResult("category", entry.Key ?? string.Empty, "error", false, ["Category key is empty or duplicated after normalization."]);
        }

        if (state.Categories.ContainsKey(key))
        {
            return new ImportItemResult("category", key, "reused", false, []);
        }

        Guid? parentId = null;
        if (!string.IsNullOrWhiteSpace(entry.ParentKey))
        {
            if (!state.Categories.TryGetValue(CategoryKey(entry.ParentKey), out var parent) || parent.ParentId is not null)
            {
                return new ImportItemResult("category", key, "error", false, ["The parent must be an existing top-level category."]);
            }
            parentId = parent.Id;
        }

        var model = new CreateCategoryModel(parentId, entry.NameAz ?? string.Empty, entry.NameEn ?? string.Empty, null, true)
        {
            ImportSlug = key
        };
        var validation = categoryValidator.Validate(model);
        if (validation.Count > 0)
        {
            return new ImportItemResult("category", key, "error", false, Describe(validation));
        }

        try
        {
            var id = dryRun ? Guid.CreateVersion7() : await createCategory.ExecuteAsync(model);
            state.Categories[key] = new AdminCategoryNodeModel(id, parentId, model.NameAz, model.NameEn, key, key, null, true, 0, 0, []);
            return new ImportItemResult("category", key, "created", false, []);
        }
        catch (ValidationFailedException exception)
        {
            return new ImportItemResult("category", key, "error", false, Describe(exception.Errors));
        }
        catch (ConflictException exception)
        {
            return new ImportItemResult("category", key, "error", false, [exception.Message]);
        }
    }

    private async Task<ImportItemResult> ImportProductAsync(
        ProductEntry entry, ImportCatalogState state, IReadOnlySet<string> duplicates, bool dryRun, bool automatic, CancellationToken cancellationToken)
    {
        var key = entry.ExternalRef?.Trim() ?? string.Empty;
        if (key.Length is 0 or > 500 || duplicates.Contains(key))
        {
            return new ImportItemResult("product", key, "error", false, ["External reference must be unique in the file and contain 1–500 characters."]);
        }

        var messages = ImmutableList.CreateBuilder<string>();
        var files = ImmutableList.CreateBuilder<Stream>();
        var failedImages = ImmutableList.CreateBuilder<string>();
        string? stage = null;
        int? httpStatus = null;
        try
        {
            var reference = state.Products.GetValueOrDefault(key);
            var existing = reference is null ? null : await adminProductQuery.QueryAsync(reference.Id);
            var model = mapper.Map(entry, state, existing, messages);
            if (automatic && existing is not null)
                model = RepairModel(model, existing);
            if (automatic && !model.IsActive && (existing is null || IsIncomplete(existing)))
                return new ImportItemResult("product", key, "error", true, [.. messages, "Product could not be completed automatically."]) { FailureStage = "validation" };
            var errors = productValidator.Validate(model);
            if (model.DescriptionAz?.Length > 5000 || model.DescriptionEn?.Length > 5000)
            {
                errors["descriptions"] = ["Descriptions must be at most 5000 characters."];
            }
            if (errors.Count > 0)
            {
                messages.AddRange(Describe(errors));
                return new ImportItemResult("product", key, "error", false, messages.ToImmutable()) { FailureStage = "validation" };
            }

            var source = entry.ImageUrls ?? [];
            if (source.Count > 10)
            {
                throw new InvalidDataException("An import item may have at most 10 images.");
            }
            if (automatic)
            {
                var known = existing is { Images.Count: > 0 } && reference?.ImageUrlsJson is { } saved
                    ? JsonSerializer.Deserialize<ImmutableList<string>>(saved) ?? [] : [];
                var successful = ImmutableList.CreateBuilder<string>();
                foreach (var image in source.Distinct(StringComparer.Ordinal))
                {
                    Stream? stream = null;
                    try
                    {
                        var url = imagePolicy.Parse(image);
                        if (known.Contains(url.AbsoluteUri, StringComparer.Ordinal)) continue;
                        stream = await DownloadWithRetryAsync(url, cancellationToken);
                        imageVerifier?.Verify(stream);
                        successful.Add(url.AbsoluteUri);
                        files.Add(stream);
                        stream = null;
                    }
                    catch (Exception exception) when (exception is InvalidDataException or IOException or HttpRequestException ||
                        exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
                    {
                        stage = "image";
                        httpStatus ??= exception is HttpRequestException { StatusCode: { } status } ? (int)status : null;
                        failedImages.Add(image);
                        messages.Add($"Image {image}: {exception.Message}");
                    }
                    finally
                    {
                        if (stream is not null) await stream.DisposeAsync();
                    }
                }
                if (files.Count == 0 && (existing is null || existing.Images.Count == 0))
                    return new ImportItemResult("product", key, "error", true, [.. messages, "At least one valid product image is required."])
                    { FailureStage = "image", HttpStatus = httpStatus, FailedImageUrls = failedImages.ToImmutable() };
                if (files.Count > 0)
                    model = model with { ImportedImages = new ImportedProductImages(successful.ToImmutable(), files.ToImmutable()) { Append = known.Count > 0 } };
            }
            else
            {
                var urls = source.Select(imagePolicy.Parse).ToImmutableList();
                var normalizedUrls = urls.Select(url => url.AbsoluteUri).ToImmutableList();
                var oldUrls = reference?.ImageUrlsJson is { } json ? JsonSerializer.Deserialize<ImmutableList<string>>(json) ?? [] : [];
                if (!dryRun && !normalizedUrls.SequenceEqual(oldUrls))
                {
                    foreach (var url in urls)
                    {
                        files.Add(await downloader.DownloadAsync(url, cancellationToken));
                    }
                    model = model with { ImportedImages = new ImportedProductImages(normalizedUrls, files.ToImmutable()) };
                }
            }

            if (!dryRun)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await saveProduct.ExecuteAsync(reference?.Id, model);
            }

            return new ImportItemResult("product", key, reference is null ? "created" : "updated", !model.IsActive, messages.ToImmutable())
            { FailureStage = stage, HttpStatus = httpStatus, FailedImageUrls = failedImages.ToImmutable() };
        }
        catch (ValidationFailedException exception)
        {
            stage ??= "validation";
            messages.AddRange(Describe(exception.Errors));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            stage ??= "image";
            messages.Add("Image download timed out.");
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or HttpRequestException or NotFoundException or ConflictException)
        {
            stage ??= "import";
            httpStatus ??= exception is HttpRequestException { StatusCode: { } status } ? (int)status : null;
            messages.Add(exception.Message);
        }
        finally
        {
            foreach (var stream in files)
            {
                await stream.DisposeAsync();
            }
        }

        return new ImportItemResult("product", key, "error", false, messages.ToImmutable())
        { FailureStage = stage ?? "import", HttpStatus = httpStatus, FailedImageUrls = failedImages.ToImmutable() };
    }

    private bool IsIncomplete(AdminProductModel product) =>
        string.IsNullOrWhiteSpace(product.NameAz) || string.IsNullOrWhiteSpace(product.NameEn) ||
        product.CategoryIds.Count == 0 || product.AudienceIds.Count == 0 || product.Images.Count == 0 || !product.Variants.Any(variant => variant.IsDefault);

    private SaveProductModel RepairModel(SaveProductModel model, AdminProductModel existing)
    {
        var variants = existing.Variants.Count == 0 ? model.Variants : existing.Variants.Select(variant =>
            new SaveVariantModel(variant.Id, variant.Volume, variant.ColorAz, variant.ColorEn, variant.ColorCode, variant.ColorHex,
                variant.Price, variant.SalePrice, variant.InStock, variant.IsDefault)).ToImmutableList();
        return model with
        {
            Brand = existing.Brand,
            NameAz = string.IsNullOrWhiteSpace(existing.NameAz) ? model.NameAz : existing.NameAz,
            NameEn = string.IsNullOrWhiteSpace(existing.NameEn) ? model.NameEn : existing.NameEn,
            SlugAz = existing.SlugAz, SlugEn = existing.SlugEn,
            DescriptionAz = existing.DescriptionAz ?? model.DescriptionAz, DescriptionEn = existing.DescriptionEn ?? model.DescriptionEn,
            CategoryIds = existing.CategoryIds.Count > 0 ? existing.CategoryIds : model.CategoryIds,
            AudienceIds = existing.AudienceIds.Count > 0 ? existing.AudienceIds : model.AudienceIds,
            Variants = variants,
            IsActive = existing.IsActive || IsIncomplete(existing) && model.IsActive
        };
    }

    private async Task<Stream> DownloadWithRetryAsync(Uri url, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return await downloader.DownloadAsync(url, cancellationToken); }
            catch (Exception exception) when (attempt < 3 && !cancellationToken.IsCancellationRequested &&
                (exception is HttpRequestException request && (request.StatusCode is null or System.Net.HttpStatusCode.TooManyRequests || (int)request.StatusCode >= 500) ||
                 exception is IOException or OperationCanceledException))
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken);
            }
        }
    }

    private string CategoryKey(string? key) => slugs.From(key, string.Empty);

    private ImmutableList<string> Describe(IReadOnlyDictionary<string, string[]> errors) =>
        [.. errors.SelectMany(pair => pair.Value.Select(message => $"{pair.Key}: {message}"))];
}
