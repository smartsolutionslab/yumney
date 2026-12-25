using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Web;
using StackExchange.Redis;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.Web;

public class FallbackRateLimitPartitionTests
{
	private static readonly RateLimitRule Rule = new("TestPolicy", 3, TimeSpan.FromMinutes(1));

	[Fact]
	public void SlidingWindow_RedisConnected_PartitionsInRedisPerPolicy()
	{
		var context = CreateContext(redisConnected: true, new RecordingLoggerFactory());

		var partition = FallbackRateLimitPartition.SlidingWindow(context, "user-1", Rule);

		partition.PartitionKey.Should().Be("TestPolicy:user-1");
	}

	[Fact]
	public void FixedWindow_RedisConnected_PartitionsInRedisPerPolicy()
	{
		var context = CreateContext(redisConnected: true, new RecordingLoggerFactory());

		var partition = FallbackRateLimitPartition.FixedWindow(context, "user-1", Rule);

		partition.PartitionKey.Should().Be("TestPolicy:user-1");
	}

	[Fact]
	public void SlidingWindow_RedisDisconnected_LimitsInMemoryUnderTheLocalKey()
	{
		var loggerFactory = new RecordingLoggerFactory();
		var context = CreateContext(redisConnected: false, loggerFactory);

		var partition = FallbackRateLimitPartition.SlidingWindow(context, "user-1", Rule);
		using var limiter = partition.Factory(partition.PartitionKey);

		partition.PartitionKey.Should().Be("local:TestPolicy:user-1");
		AcquireAll(limiter, 4).Should().Equal(true, true, true, false);
		loggerFactory.Warnings.Should().ContainSingle().Which.Should().Contain("TestPolicy");
	}

	[Fact]
	public void FixedWindow_RedisDisconnected_LimitsInMemoryUnderTheLocalKey()
	{
		var loggerFactory = new RecordingLoggerFactory();
		var context = CreateContext(redisConnected: false, loggerFactory);

		var partition = FallbackRateLimitPartition.FixedWindow(context, "user-1", Rule);
		using var limiter = partition.Factory(partition.PartitionKey);

		partition.PartitionKey.Should().Be("local:TestPolicy:user-1");
		AcquireAll(limiter, 4).Should().Equal(true, true, true, false);
		loggerFactory.Warnings.Should().ContainSingle().Which.Should().NotContain("user-1");
	}

	private static bool[] AcquireAll(System.Threading.RateLimiting.RateLimiter limiter, int count) =>
		Enumerable.Range(0, count).Select(_ => limiter.AttemptAcquire().IsAcquired).ToArray();

	private static DefaultHttpContext CreateContext(bool redisConnected, ILoggerFactory loggerFactory)
	{
		var redis = Substitute.For<IConnectionMultiplexer>();
		redis.IsConnected.Returns(redisConnected);
		var services = new ServiceCollection()
			.AddSingleton(redis)
			.AddSingleton(loggerFactory)
			.BuildServiceProvider();
		return new DefaultHttpContext { RequestServices = services };
	}

	private sealed class RecordingLoggerFactory : ILoggerFactory
	{
		public List<string> Warnings { get; } = [];

		public ILogger CreateLogger(string categoryName) => new RecordingLogger(Warnings);

		public void AddProvider(ILoggerProvider provider)
		{
		}

		public void Dispose()
		{
		}
	}

	private sealed class RecordingLogger(List<string> warnings) : ILogger
	{
		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel == LogLevel.Warning) warnings.Add(formatter(state, exception));
		}
	}
}
