using System.Net;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketClient(HttpClient http) : IBirMarketClient
{
    public async Task<string> GetAsync(Uri url, CancellationToken cancellationToken)
    {
        if (url.Scheme != Uri.UriSchemeHttps || url.Host != "birmarket.az" || !url.IsDefaultPort || url.UserInfo.Length != 0)
        {
            throw new InvalidDataException("Only the public BirMarket HTTPS catalog is supported.");
        }
        for (var attempt = 0; ; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
            HttpResponseMessage response;
            try
            {
                response = await http.GetAsync(url, cancellationToken);
            }
            catch (Exception exception) when (attempt < 2 && !cancellationToken.IsCancellationRequested &&
                (exception is HttpRequestException or OperationCanceledException))
            {
                await Task.Delay(TimeSpan.FromSeconds(2 * (attempt + 1)), cancellationToken);
                continue;
            }
            using (response)
            {
                if (attempt < 2 && (response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500))
                {
                    var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(2 * (attempt + 1));
                    if (delay > TimeSpan.FromSeconds(30)) response.EnsureSuccessStatusCode();
                    if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellationToken);
                    continue;
                }
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync(cancellationToken);
            }
        }
    }
}
