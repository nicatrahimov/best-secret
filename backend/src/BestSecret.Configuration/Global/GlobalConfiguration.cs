namespace BestSecret.Configuration.Global;

public sealed record GlobalConfiguration(
    DatabaseConfiguration Database,
    SiteConfiguration Site,
    ApiConfiguration Api,
    JwtConfiguration Jwt,
    AdminConfiguration Admin,
    StorageConfiguration Storage)
{
    public OrdersConfiguration Orders { get; init; } = new(10);

    public TelegramConfiguration Telegram { get; init; } = new(null, null);
}
