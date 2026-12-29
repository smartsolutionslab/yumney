using System.Threading.RateLimiting;
using Aspire.Hosting.Testing;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.Shared.Web;
using StackExchange.Redis;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Shared;

/// <summary>
/// Two API replicas share one rate limit through Redis (US-140, TC-140-01).
/// Each replica is represented by its own Redis connection and limiter.
/// </summary>
/// <param name="fixture">Shared Aspire host providing Redis.</param>
[Collection(AspireCollection.Name)]
public class DistributedRateLimitTests(AspireFixture fixture)
{
	private static readonly RateLimitRule Rule = new("MultiInstanceTest", 10, TimeSpan.FromMinutes(5));

	[Fact]
	public async Task SlidingWindow_TwoReplicas_ShareTheLimit()
	{
		var granted = await CountGrantedAsync(FallbackRateLimitPartition.SlidingWindow);

		granted.Should().Be(Rule.PermitLimit);
	}

	[Fact]
	public async Task FixedWindow_TwoReplicas_ShareTheLimit()
	{
		var granted = await CountGrantedAsync(FallbackRateLimitPartition.FixedWindow);

		granted.Should().Be(Rule.PermitLimit);
	}

	private async Task<int> CountGrantedAsync(
		Func<HttpContext, string, RateLimitRule, RateLimitPartition<string>> createPartition)
	{
		var connectionString = await fixture.App.GetConnectionStringAsync("redis");
		await using var firstRedis = await ConnectionMultiplexer.ConnectAsync(connectionString!);
		await using var secondRedis = await ConnectionMultiplexer.ConnectAsync(connectionString!);
		var user = $"user-{Guid.NewGuid():N}";
		await using var firstReplica = CreateLimiter(firstRedis);
		await using var secondReplica = CreateLimiter(secondRedis);

		var granted = 0;
		for (var request = 0; request < Rule.PermitLimit; request++)
		{
			using var first = await firstReplica.AcquireAsync();
			using var second = await secondReplica.AcquireAsync();
			if (first.IsAcquired) granted++;
			if (second.IsAcquired) granted++;
		}

		return granted;

		RateLimiter CreateLimiter(IConnectionMultiplexer redis)
		{
			var services = new ServiceCollection().AddSingleton(redis).BuildServiceProvider();
			var partition = createPartition(new DefaultHttpContext { RequestServices = services }, user, Rule);
			return partition.Factory(partition.PartitionKey);
		}
	}
}
