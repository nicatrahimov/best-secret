using BestSecret.Api.Features.Import.Entries;
using BestSecret.Api.Features.Import;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Products.Models;
using BestSecret.Products.Queries;
using NSubstitute;

namespace BestSecret.Api.Tests.Import;

public sealed class BirMarketVariantMapperTests
{
    [Fact]
    public async Task Maps_matching_sources_to_imported_variants_but_never_links_manual_products()
    {
        var importedId = Guid.CreateVersion7();
        var variantId = Guid.CreateVersion7();
        var manualId = Guid.CreateVersion7();
        var addedId = Guid.CreateVersion7();
        var catalog = Substitute.For<IImportCatalogQuery>();
        catalog.QueryAsync().Returns(new ImportCatalogState([], [], [])
        {
            ExistingProducts = [
                new ImportedProductReference(importedId, "birmarket:1", null, "Lattafa", "Khamrah", "Khamrah"),
                new ImportedProductReference(manualId, null, null, "Lattafa", "Asad", "Asad")
            ]
        });
        var products = Substitute.For<IGetAdminProductQuery>();
        products.QueryAsync(importedId).Returns(new AdminProductModel(importedId, "Lattafa", "Khamrah", "Khamrah", "khamrah", "khamrah",
            null, null, true, false, false, false, 0, "birmarket:1", [], [],
            [new ProductVariantModel(variantId, "100 ml", null, null, null, null, 100m, null, 0, true, true)], [], default));
        var appender = Substitute.For<IBirMarketVariantAppender>();
        appender.ExecuteAsync(importedId, Arg.Any<VariantEntry>(), CancellationToken.None).Returns(addedId);
        var mapper = new BirMarketVariantMapper(catalog, new ImportProductIdentity(), products, appender, new BirMarketVariantIdentity());
        var result = await mapper.ExecuteAsync([Entry("2", "Khamrah", "100ml"), Entry("3", "Khamrah", "50 ml"), Entry("4", "Asad", "100 ml")],
            new Dictionary<string, Guid>(), CancellationToken.None);
        Assert.Equal(variantId, result.Mapped["2"]);
        Assert.Equal(addedId, result.Mapped["3"]);
        Assert.False(result.Mapped.ContainsKey("4"));
        Assert.Equal(1, result.AddedVariants);
        Assert.Equal(1, result.Skipped);
        await products.DidNotReceive().QueryAsync(manualId);
    }

    private ProductEntry Entry(string id, string name, string volume) => new($"birmarket:{id}", "Lattafa", name, "", null, null,
        false, false, false, false, [], [], [], [new VariantEntry(volume, null, null, null, null, 10m, null, false, true)]);
}
