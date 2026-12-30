using System.Collections.Immutable;
using System.Text.Json;
using BestSecret.Api.Features.Import.BirMarket;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace BestSecret.Api.Tests.Import;

public sealed class BirMarketImportFailuresTests
{
    [Fact]
    public async Task Failure_is_saved_with_product_link_and_only_resolved_sources_are_removed()
    {
        var transaction = Substitute.For<IBestSecretTransaction>();
        var factory = Substitute.For<IBestSecretTransactionFactory>();
        factory.BeginAsync().Returns(transaction);
        var service = new BirMarketImportFailures(Substitute.For<IBestSecretQuery<BirMarketFailedImportRow>>(),
            Substitute.For<IBestSecretQuery<string>>(), factory, Substitute.For<ILogger<BirMarketImportFailures>>());
        const string url = "https://birmarket.az/product/123-fixture";
        await service.SaveAsync([new("123", url, "Fixture", "TREND", "image", "Missing", 404) { ImageUrls = ["https://cdn.example.com/missing.webp"] },
            new("123", url, "Fixture", "TREND", "image", "Second image missing", 404)], ["123", "456"]);
        await transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("ON CONFLICT (source_id)")),
            Arg.Is<object>(parameters => JsonSerializer.SerializeToElement(parameters).GetProperty("ProductUrl").GetString() == url &&
                JsonSerializer.SerializeToElement(parameters).GetProperty("httpStatus").GetInt32() == 404 &&
                JsonSerializer.SerializeToElement(parameters).GetProperty("imageUrls")[0].GetString() == "https://cdn.example.com/missing.webp"));
        await transaction.Received(1).ExecuteAsync(Arg.Is<string>(sql => sql.Contains("DELETE FROM birmarket_failed_imports")),
            Arg.Is<object>(parameters => JsonSerializer.SerializeToElement(parameters).GetProperty("ids").GetArrayLength() == 1 &&
                JsonSerializer.SerializeToElement(parameters).GetProperty("ids")[0].GetString() == "456"));
        await transaction.Received(1).CommitAsync();
    }

    [Fact]
    public async Task Existing_incomplete_imports_are_selected_for_repair()
    {
        var query = Substitute.For<IBestSecretQuery<string>>();
        query.QueryAsync(Arg.Any<string>()).Returns(ImmutableList.Create("birmarket:123"));
        var service = new BirMarketImportFailures(Substitute.For<IBestSecretQuery<BirMarketFailedImportRow>>(), query,
            Substitute.For<IBestSecretTransactionFactory>(), Substitute.For<ILogger<BirMarketImportFailures>>());
        Assert.Equal(["birmarket:123"], await service.QueryRepairReferencesAsync());
        await query.Received(1).QueryAsync(Arg.Is<string>(sql => sql.Contains("p.external_ref LIKE 'birmarket:%'") &&
            sql.Contains("product_images") && sql.Contains("product_audiences")));
    }

    [Fact]
    public async Task Failed_import_query_reads_array_as_json_text_and_preserves_nullable_fields()
    {
        var query = Substitute.For<IBestSecretQuery<BirMarketFailedImportRow>>();
        var time = DateTime.UtcNow;
        const string missingImage = "https://cdn.example.com/missing.webp?a=1&b=2";
        var row = new BirMarketFailedImportRow("123", "https://birmarket.az/product/123-fixture", null, "TREND",
            "image", "Missing", null, 2, time, time, JsonSerializer.Serialize(new[] { missingImage }));
        query.QueryAsync(Arg.Any<string>()).Returns(ImmutableList.Create(row, row with { SourceId = "456", ImageUrlsJson = "[]" }));
        var service = new BirMarketImportFailures(query, Substitute.For<IBestSecretQuery<string>>(),
            Substitute.For<IBestSecretTransactionFactory>(), Substitute.For<ILogger<BirMarketImportFailures>>());

        var result = await service.QueryAsync();
        Assert.Equal(2, result.Count);
        Assert.Null(result[0].ProductName);
        Assert.Null(result[0].HttpStatus);
        Assert.Equal(2, result[0].Attempts);
        var images = result[0].ImageUrls;
        Assert.NotNull(images);
        Assert.Equal([missingImage], images);
        Assert.Empty(result[1].ImageUrls!);
        await query.Received(1).QueryAsync(Arg.Is<string>(sql => sql.Contains("array_to_json(image_urls)::text AS \"ImageUrlsJson\"")));
    }
}
