using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RedisRateLimiting;
using StackExchange.Redis;

namespace SmartSolutionsLab.Yumney.Shared.Web;

/// <summary>
/// Rate-limit partitions that count in Redis, so the limit holds across all
/// replicas, and fall back to an in-memory limiter while Redis is
/// disconnected. In the fallback each replica counts on its own (N replicas
/// allow N × the limit), which beats failing every rate-limited request
/// during a Redis failover. The in-memory partitions use their own key
/// prefix, so the Redis limiter takes over again once Redis reconnects.
/// </summary>
public static partial class FallbackRateLimitPartition
{
	public const string LocalKeyPrefix = "local:";

	private const string LoggerCategory = "SmartSolutionsLab.Yumney.Shared.Web.RateLimiting";

	public static RateLimitPartition<string> SlidingWindow(HttpContext context, string key, RateLimitRule rule)
	{
		var redis = context.RequestServices.GetRequiredService<IConnectionMultiplexer>();
		if (redis.IsConnected)
		{
			return RedisRateLimitPartition.GetSlidingWindowRateLimiter(CounterKey(key, rule), _ => new RedisSlidingWindowRateLimiterOptions
			{
				PermitLimit = rule.PermitLimit,
				Window = rule.Window,
				ConnectionMultiplexerFactory = () => redis,
			});
		}

		return RateLimitPartition.GetSlidingWindowLimiter(LocalKeyPrefix + CounterKey(key, rule), _ =>
		{
			LogFallback(context, rule);
			return new SlidingWindowRateLimiterOptions
			{
				PermitLimit = rule.PermitLimit,
				Window = rule.Window,
				SegmentsPerWindow = 6,
				QueueLimit = 0,
			};
		});
	}

	public static RateLimitPartition<string> FixedWindow(HttpContext context, string key, RateLimitRule rule)
	{
		var redis = context.RequestServices.GetRequiredService<IConnectionMultiplexer>();
		if (redis.IsConnected)
		{
			return RedisRateLimitPartition.GetFixedWindowRateLimiter(CounterKey(key, rule), _ => new RedisFixedWindowRateLimiterOptions
			{
				PermitLimit = rule.PermitLimit,
				Window = rule.Window,
				ConnectionMultiplexerFactory = () => redis,
			});
		}

		return RateLimitPartition.GetFixedWindowLimiter(LocalKeyPrefix + CounterKey(key, rule), _ =>
		{
			LogFallback(context, rule);
			return new FixedWindowRateLimiterOptions
			{
				PermitLimit = rule.PermitLimit,
				Window = rule.Window,
				QueueLimit = 0,
			};
		});
	}

	// All hosts count in the same Redis. Without the policy in the key, a user's
	// MCP calls and recipe imports would use up one shared counter.
	private static string CounterKey(string key, RateLimitRule rule) => $"{rule.Policy}:{key}";

	// Runs once per in-memory partition, so a Redis outage logs once per
	// caller and policy instead of once per request. The key (a user id or an
	// IP address) is deliberately not logged.
	private static void LogFallback(HttpContext context, RateLimitRule rule)
	{
		var logger = context.RequestServices.GetService<ILoggerFactory>()?.CreateLogger(LoggerCategory);
		if (logger is not null) LogRedisUnavailable(logger, rule.Policy);
	}

	[LoggerMessage(Level = LogLevel.Warning, Message = "Redis is disconnected: rate-limit policy {Policy} counts in memory on this replica")]
	private static partial void LogRedisUnavailable(ILogger logger, string policy);
}
