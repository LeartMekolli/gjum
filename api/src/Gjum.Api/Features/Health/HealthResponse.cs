namespace Gjum.Api.Features.Health;

/// <summary>Overall health plus one entry per check. Names and statuses only, never failure details.</summary>
public sealed record HealthResponse(string Status, IReadOnlyList<HealthCheckEntry> Checks);

public sealed record HealthCheckEntry(string Name, string Status);
