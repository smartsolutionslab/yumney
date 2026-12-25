using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SmartSolutionsLab.Yumney.Mcp.Server.Discovery;
using SmartSolutionsLab.Yumney.Shared.Capabilities;
using Xunit;

namespace SmartSolutionsLab.Yumney.Mcp.Server.Tests.Discovery;

public class CapabilityDiscoveryHealthCheckTests
{
	private readonly AggregatedCapabilityRegistry registry = new();

	[Fact]
	public async Task CheckHealth_NothingDiscovered_IsUnhealthy()
	{
		var result = await new CapabilityDiscoveryHealthCheck(registry).CheckHealthAsync(new HealthCheckContext());

		result.Status.Should().Be(HealthStatus.Unhealthy);
	}

	[Fact]
	public async Task CheckHealth_OneModuleDiscovered_IsHealthy()
	{
		registry.SetManifest("recipes-api", new CapabilityManifest("recipes-api", []));

		var result = await new CapabilityDiscoveryHealthCheck(registry).CheckHealthAsync(new HealthCheckContext());

		result.Status.Should().Be(HealthStatus.Healthy);
	}
}
