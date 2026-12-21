namespace Gjum.Api.Tests;

/// <summary>
/// CORS as deployed: Production, with the GitHub Pages origin configured. CORS headers don't depend
/// on the database, so the API points at a port where nothing listens and no container is needed.
/// </summary>
public sealed class CorsTests : IAsyncDisposable
{
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=gjum;Username=gjum;Password=gjum";
    private const string WebOrigin = "https://leartmekolli.github.io";

    private readonly GjumApiFactory _factory = new(
        UnreachableDatabase,
        environment: "Production",
        settings: new Dictionary<string, string> { ["Cors:AllowedOrigins:0"] = WebOrigin });

    private readonly HttpClient _client;

    public CorsTests() => _client = _factory.CreateClient();

    [Fact]
    public async Task Configured_origin_is_allowed_in_production()
    {
        var response = await GetHealthFrom(WebOrigin);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Equal(WebOrigin, origins.Single());
    }

    [Fact]
    public async Task Unknown_origin_is_not_allowed()
    {
        var response = await GetHealthFrom("https://evil.example");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Expo_dev_origin_is_not_allowed_in_production()
    {
        var response = await GetHealthFrom("http://localhost:8081");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private async Task<HttpResponseMessage> GetHealthFrom(string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", origin);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();
}
