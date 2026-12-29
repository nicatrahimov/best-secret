namespace BestSecret.Api.DevSeed;

internal interface IDevAdminPasswordReset
{
    Task<string> ExecuteAsync();
}
