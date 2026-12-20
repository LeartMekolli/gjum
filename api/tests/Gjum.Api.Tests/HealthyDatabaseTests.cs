using System.Net;
using System.Net.Http.Json;
using Gjum.Api.Features.Health;
using Testcontainers.PostgreSql;

namespace Gjum.Api.Tests;

public sealed class HealthyDatabaseTests(HealthyDatabaseTests.Api api) : IClassFixture<HealthyDatabaseTests.Api>
{
    private readonly HttpClient _client = api.Factory.CreateClient();

    [Fact]
    public async Task Health_is_healthy_when_database_reachable()
    {
        var response = await _client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>(TestContext.Current.CancellationToken);
        Assert.Equal("Healthy", body!.Status);
        Assert.NotEmpty(body.Checks);
    }

    [Fact]
    public async Task Cors_allows_expo_web_origin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", "http://localhost:8081");

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Equal("http://localhost:8081", origins.Single());
    }

    /// <summary>One Postgres container and one API for this class; nothing shared with other classes.</summary>
    public sealed class Api : IAsyncLifetime
    {
        private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

        public GjumApiFactory Factory { get; private set; } = null!;

        public async ValueTask InitializeAsync()
        {
            await _postgres.StartAsync();
            Factory = new GjumApiFactory(_postgres.GetConnectionString());
        }

        public async ValueTask DisposeAsync()
        {
            await Factory.DisposeAsync();
            await _postgres.DisposeAsync();
        }
    }
}
