using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gjum.Api.Features.Health;

public static class HealthEndpoint
{
    /// <summary>
    /// GET /health: 200 when every check is healthy, 503 otherwise. A normal endpoint (not MapHealthChecks)
    /// so it is described in the OpenAPI spec and the app gets a typed client for it.
    /// </summary>
    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", GetHealth)
            .WithName("GetHealth")
            .Produces<HealthResponse>(StatusCodes.Status200OK)
            .Produces<HealthResponse>(StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    private static async Task<IResult> GetHealth(HealthCheckService health, CancellationToken cancellationToken)
    {
        var report = await health.CheckHealthAsync(cancellationToken);

        // Only names and statuses: a failed check's exception carries hosts, ports and messages.
        var body = new HealthResponse(
            report.Status.ToString(),
            report.Entries.Select(e => new HealthCheckEntry(e.Key, e.Value.Status.ToString())).ToList());

        return report.Status == HealthStatus.Healthy
            ? TypedResults.Ok(body)
            : TypedResults.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
