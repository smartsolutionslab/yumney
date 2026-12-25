using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SmartSolutionsLab.Yumney.Mcp.Server.Discovery;

/// <summary>
/// Keeps a fresh replica out of the load balancer until it knows at least one
/// module's tools. Before that it would answer MCP clients with an empty list.
/// </summary>
/// <param name="registry">Registry the discovery service fills.</param>
public sealed class CapabilityDiscoveryHealthCheck(AggregatedCapabilityRegistry registry) : IHealthCheck
{
	public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
		Task.FromResult(registry.Manifests.Count > 0
			? HealthCheckResult.Healthy()
			: HealthCheckResult.Unhealthy("No module capabilities discovered yet"));
}
