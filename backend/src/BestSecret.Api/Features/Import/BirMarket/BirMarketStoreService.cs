using System.Collections.Immutable;
using System.Text.RegularExpressions;
using BestSecret.Sql.Queries;
using BestSecret.Sql.Transactions;

namespace BestSecret.Api.Features.Import.BirMarket;

internal sealed class BirMarketStoreService(IBestSecretQuery<BirMarketStore> query, IBestSecretTransactionFactory transactions)
    : IGetBirMarketStoresQuery, ISaveBirMarketStoreCommand, ISetBirMarketStoreEnabledCommand, ISetBirMarketStorePriorityCommand
{
    private const string QuerySql = """
        SELECT id AS "Id", name AS "Name", catalog_url AS "CatalogUrl", is_enabled AS "IsEnabled", priority AS "Priority"
        FROM birmarket_stores ORDER BY priority, created_at, merchant_key
        """;
    private const string InsertSql = """
        INSERT INTO birmarket_stores (id, merchant_key, name, catalog_url, is_enabled)
        VALUES (@id, @merchantKey, @name, @catalogUrl, true)
        """;
    private const string SetEnabledSql = """
        UPDATE birmarket_stores SET is_enabled = @isEnabled WHERE id = @id
        """;
    private const string SetPrioritySql = "UPDATE birmarket_stores SET priority = @priority WHERE id = @id";

    public Task<ImmutableList<BirMarketStore>> QueryAsync() => query.QueryAsync(QuerySql);

    public async Task<BirMarketStore> ExecuteAsync(SaveBirMarketStoreRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 100)
            throw new BirMarketStoreValidationException(new Dictionary<string, string[]> { ["name"] = ["Enter a store name of at most 100 characters."] });
        if (!Uri.TryCreate(request.CatalogUrl?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.Host != "birmarket.az" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw InvalidUrl();
        var match = Regex.Match(uri.AbsolutePath, @"^/merchant/(?<id>[0-9]+)-[a-zA-Z0-9-]+/?$", RegexOptions.CultureInvariant);
        if (!match.Success || uri.AbsoluteUri.Length > 500) throw InvalidUrl();
        var id = Guid.CreateVersion7();
        var catalogUrl = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        await using var transaction = await transactions.BeginAsync();
        await transaction.ExecuteAsync(InsertSql, new { id, merchantKey = match.Groups["id"].Value, name, catalogUrl });
        await transaction.CommitAsync();
        return new BirMarketStore(id, name, catalogUrl, true);
    }

    public async Task<bool> ExecuteAsync(Guid id, bool isEnabled)
    {
        await using var transaction = await transactions.BeginAsync();
        var changed = await transaction.ExecuteAsync(SetEnabledSql, new { id, isEnabled });
        await transaction.CommitAsync();
        return changed == 1;
    }

    public async Task<bool> ExecuteAsync(Guid id, int priority)
    {
        if (priority is < 1 or > 10000)
            throw new BirMarketStoreValidationException(new Dictionary<string, string[]> { ["priority"] = ["Priority must be between 1 and 10000."] });
        await using var transaction = await transactions.BeginAsync();
        var changed = await transaction.ExecuteAsync(SetPrioritySql, new { id, priority });
        await transaction.CommitAsync();
        return changed == 1;
    }

    private BirMarketStoreValidationException InvalidUrl() => new(new Dictionary<string, string[]>
    {
        ["catalogUrl"] = ["Use a valid https://birmarket.az/merchant/<id>-<slug> link without query parameters."]
    });
}
