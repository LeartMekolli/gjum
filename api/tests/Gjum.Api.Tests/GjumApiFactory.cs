using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Gjum.Api.Tests;

/// <summary>
/// Runs the real API in memory against the given Postgres connection string,
/// in the given environment and with extra configuration settings.
/// </summary>
public sealed class GjumApiFactory(
    string connectionString,
    string environment = "Development",
    IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);

        // UseSetting (not ConfigureAppConfiguration) so the values are already there
        // while Program.cs registers services.
        builder.UseSetting("ConnectionStrings:gjum", connectionString);
        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }
    }
}
