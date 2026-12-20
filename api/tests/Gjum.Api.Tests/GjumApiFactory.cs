using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Gjum.Api.Tests;

/// <summary>Runs the real API in memory against the given Postgres connection string.</summary>
public sealed class GjumApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        // UseSetting (not ConfigureAppConfiguration) so the value is already there
        // while Program.cs registers the Npgsql data source.
        builder.UseSetting("ConnectionStrings:gjum", connectionString);
}
