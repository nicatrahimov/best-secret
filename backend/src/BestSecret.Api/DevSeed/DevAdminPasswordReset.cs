using BestSecret.Admins.Commands;
using BestSecret.Admins.Queries;
using BestSecret.Configuration;
using Npgsql;

namespace BestSecret.Api.DevSeed;

internal sealed class DevAdminPasswordReset(
    IHostEnvironment environment,
    IBestSecretConfiguration configuration,
    IGetAdminUsersQuery users,
    ISetAdminPasswordCommand setPassword) : IDevAdminPasswordReset
{
    public async Task<string> ExecuteAsync()
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("Password reset is available only in Development.");
        }

        var global = configuration.Global;
        var database = new NpgsqlConnectionStringBuilder(global.Database.ConnectionString);
        if (database.Host is not ("localhost" or "127.0.0.1" or "::1") || database.Port != 5433 || database.Database != "bestsecret")
        {
            throw new InvalidOperationException("Password reset requires the local development database (bestsecret, port 5433).");
        }

        var username = global.Admin.Username?.Trim();
        var password = global.Admin.Password;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Admin username and ADMIN__PASSWORD must be configured.");
        }

        var admin = (await users.QueryAsync()).SingleOrDefault(user =>
            string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase));
        if (admin is null)
        {
            throw new InvalidOperationException("The configured admin account does not exist. Start the API to initialize the first admin if the database is empty.");
        }

        await setPassword.ExecuteAsync(admin.Id, password);
        return admin.Username;
    }
}
