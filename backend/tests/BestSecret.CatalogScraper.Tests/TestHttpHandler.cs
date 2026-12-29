namespace BestSecret.CatalogScraper.Tests;

internal sealed class TestHttpHandler(HttpResponseMessage response) : HttpMessageHandler
{
    public Uri? RequestUri { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestUri = request.RequestUri;
        return Task.FromResult(response);
    }
}
