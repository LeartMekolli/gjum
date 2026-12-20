using System.Net;
using System.Net.Http.Json;
using Gjum.Api.Features.Health;

namespace Gjum.Api.Tests;

/// <summary>No container: the API points at a port where nothing listens, so Postgres is unreachable.</summary>
public sealed class UnreachableDatabaseTests : IAsyncDisposable
{
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=gjum;Username=gjum;Password=gjum";

    private readonly GjumApiFactory _factory = new(UnreachableDatabase);
    private readonly HttpClient _client;

    public UnreachableDatabaseTests() => _client = _factory.CreateClient();

    [Fact]
    public async Task Health_is_unhealthy_when_database_unreachable()
    {
        var response = await _client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken);
        Assert.Equal("Unhealthy", body!.Status);
    }

    [Fact]
    public async Task Unhealthy_body_has_no_failure_details()
    {
        var response = await _client.GetAsync("/health", TestContext.Current.CancellationToken);
        var raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("\"checks\"", raw);
        Assert.DoesNotContain("127.0.0.1", raw);
        Assert.DoesNotContain("Port", raw);
        Assert.DoesNotContain("Exception", raw);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();
}
