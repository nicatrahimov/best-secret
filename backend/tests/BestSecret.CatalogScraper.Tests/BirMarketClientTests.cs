using BestSecret.Api.Features.Import.BirMarket;
using System.Net;

namespace BestSecret.CatalogScraper.Tests;

public sealed class BirMarketClientTests
{
    [Fact]
    public async Task Rejects_external_hosts_and_returns_public_catalog_html()
    {
        using var handler = new TestHttpHandler(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("catalog") });
        using var http = new HttpClient(handler);
        var client = new BirMarketClient(http);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetAsync(new Uri("https://example.com/"), CancellationToken.None));
        Assert.Null(handler.RequestUri);
        Assert.Equal("catalog", await client.GetAsync(new Uri("https://birmarket.az/merchant/15647-bestsecret"), CancellationToken.None));
        Assert.Equal("birmarket.az", handler.RequestUri?.Host);
    }
}
