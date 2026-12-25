using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SmartSolutionsLab.Yumney.Mcp.Server.Discovery;
using SmartSolutionsLab.Yumney.Shared.Capabilities;
using Xunit;

namespace SmartSolutionsLab.Yumney.Mcp.Server.Tests.Discovery;

public class CapabilityDiscoveryServiceTests
{
	private readonly AggregatedCapabilityRegistry registry = new();
	private readonly FakeTimeProvider clock = new();

	[Fact]
	public async Task ExecuteAsync_FetchesManifestForEveryKnownHost()
	{
		var service = CreateService(BuildFactoryReturningManifestForEveryHost());

		await service.StartAsync(CancellationToken.None);
		await service.ExecuteTask!;

		registry.Manifests.Keys.Should().BeEquivalentTo(KnownCapabilityHosts.ServiceNames);
	}

	[Fact]
	public async Task ExecuteAsync_OneHostFails_OthersStillRecorded()
	{
		var failing = new StubHandler(HttpStatusCode.InternalServerError, "boom");
		var service = CreateService(BuildFactoryReturningManifestForEveryHost(("shopping-api", failing)));

		await service.StartAsync(CancellationToken.None);
		await AdvanceUntilAsync(() => failing.Requests >= 2);
		await service.StopAsync(CancellationToken.None);

		registry.Manifests.Keys.Should().BeEquivalentTo(KnownCapabilityHosts.ServiceNames.Except(["shopping-api"]));
	}

	[Fact]
	public async Task ExecuteAsync_NullManifestPayload_DoesNotRecordEntry()
	{
		var empty = new StubHandler(HttpStatusCode.OK, "null");
		var service = CreateService(BuildFactoryReturningManifestForEveryHost(("shopping-api", empty)));

		await service.StartAsync(CancellationToken.None);
		await AdvanceUntilAsync(() => empty.Requests >= 2);
		await service.StopAsync(CancellationToken.None);

		registry.Manifests.Should().NotContainKey("shopping-api");
	}

	[Fact]
	public async Task ExecuteAsync_HostAnswersLate_IsStillDiscovered()
	{
		var manifest = new CapabilityManifest("shopping-api", [Descriptor("tool_a", "shopping-api")]);
		var late = new StubHandler(HttpStatusCode.OK, JsonSerializer.Serialize(manifest), failures: 30);
		var service = CreateService(BuildFactoryReturningManifestForEveryHost(("shopping-api", late)));

		await service.StartAsync(CancellationToken.None);
		await AdvanceUntilAsync(() => service.ExecuteTask!.IsCompleted);

		registry.Manifests.Should().ContainKey("shopping-api");
	}

	private static IHttpClientFactory BuildFactoryReturningManifestForEveryHost(params (string ServiceName, StubHandler Handler)[] exceptions)
	{
		var handlers = exceptions.ToDictionary(exception => exception.ServiceName, exception => exception.Handler);
		var factory = Substitute.For<IHttpClientFactory>();
		foreach (var serviceName in KnownCapabilityHosts.ServiceNames)
		{
			var manifest = new CapabilityManifest(serviceName, [Descriptor("tool_a", serviceName), Descriptor("tool_b", serviceName)]);
			var handler = handlers.GetValueOrDefault(serviceName) ?? new StubHandler(HttpStatusCode.OK, JsonSerializer.Serialize(manifest));
			factory.CreateClient(serviceName).Returns(new HttpClient(handler) { BaseAddress = new Uri("http://stub") });
		}

		return factory;
	}

	private static CapabilityDescriptor Descriptor(string name, string serviceName) =>
		new(name, $"{name} on {serviceName}", CapabilitySurface.All, "GET", $"/{name}");

	private CapabilityDiscoveryService CreateService(IHttpClientFactory factory) =>
		new(factory, registry, clock, NullLogger<CapabilityDiscoveryService>.Instance);

	// The service runs on another thread, so the clock moves until it has got there.
	private async Task AdvanceUntilAsync(Func<bool> condition)
	{
		for (var attempt = 0; attempt < 1000 && !condition(); attempt++)
		{
			clock.Advance(TimeSpan.FromMinutes(1));
			await Task.Delay(5);
		}

		condition().Should().BeTrue();
	}

	private sealed class StubHandler(HttpStatusCode status, string body, int failures = 0) : HttpMessageHandler
	{
		private int requests;

		public int Requests => Volatile.Read(ref requests);

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			var failed = Interlocked.Increment(ref requests) <= failures;
			return Task.FromResult(new HttpResponseMessage(failed ? HttpStatusCode.ServiceUnavailable : status)
			{
				Content = new StringContent(body, Encoding.UTF8, "application/json"),
			});
		}
	}
}
