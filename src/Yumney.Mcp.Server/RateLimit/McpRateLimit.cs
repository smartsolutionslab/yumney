using System.Diagnostics.Metrics;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using RedisRateLimiting;
using StackExchange.Redis;

namespace SmartSolutionsLab.Yumney.Mcp.Server.RateLimit;

/// <summary>
/// Sliding-window Redis-backed rate-limit policy applied to <c>/mcp</c>.
/// Public MCP means public load — without per-user limits a runaway LLM
/// session could fan out tool calls at the model's max rate and drown
/// the downstream module APIs.
/// </summary>
public static partial class McpRateLimit
{
	/// <summary>Policy name registered with the rate-limiter and applied to the MCP route.</summary>
	public const string PolicyName = "Mcp";

	/// <summary>Per-user ceiling. Starting value — revise against the `mcp.rate_limit.rejections` counter.</summary>
	public const int PermitLimit = 60;

	/// <summary>Meter name for telemetry exporters.</summary>
	public const string MeterName = "Yumney.Mcp.Server.RateLimit";

	/// <summary>Key prefix of the in-memory partitions used while Redis is disconnected.</summary>
	public const string LocalKeyPrefix = "local:";

	/// <summary>Window length matching <see cref="PermitLimit"/>.</summary>
	public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

#pragma warning disable SA1303, SA1311
	private static readonly Meter meter = new(MeterName);
	private static readonly Counter<long> rejections = meter.CreateCounter<long>(
		name: "mcp.rate_limit.rejections",
		unit: "{request}",
		description: "Number of MCP requests rejected by the rate limiter.");
#pragma warning restore SA1303, SA1311

	/// <summary>
	/// Registers the MCP policy on <paramref name="options"/>. Skips real
	/// limiting when <paramref name="isE2ETests"/> so the Playwright suite
	/// doesn't trip on burst patterns it generates intentionally.
	/// </summary>
	/// <param name="options">Rate-limiter options builder.</param>
	/// <param name="isE2ETests">True when running under the E2E harness.</param>
	public static void AddMcpPolicy(this RateLimiterOptions options, bool isE2ETests)
	{
		options.AddPolicy(PolicyName, context =>
		{
			if (isE2ETests)
			{
				return RateLimitPartition.GetNoLimiter("e2e-tests");
			}

			return Partition(context);
		});

		options.OnRejected = async (rejectionContext, cancellationToken) =>
		{
			rejections.Add(1);
			var response = rejectionContext.HttpContext.Response;
			response.StatusCode = StatusCodes.Status429TooManyRequests;
			response.Headers.RetryAfter = ((int)Window.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
			response.ContentType = "application/json";

			// Phrased so the LLM can read the body and back off without
			// further prompting — `retry_after_seconds` is the actionable bit.
			var body = JsonSerializer.Serialize(new
			{
				error = "rate_limit_exceeded",
				message = $"Yumney MCP allows up to {PermitLimit} tool calls per minute per user. Wait and retry.",
				retry_after_seconds = (int)Window.TotalSeconds,
			});
			await response.WriteAsync(body, cancellationToken);
		};
	}

	/// <summary>
	/// Counts in Redis so the limit holds across replicas. While Redis is
	/// disconnected each replica counts in memory under a "local:" key (the
	/// same fallback as Shared.Web's FallbackRateLimitPartition, which this
	/// host does not reference), so a Redis failover does not fail every call.
	/// </summary>
	/// <param name="context">Inbound request.</param>
	/// <returns>The Redis partition, or the in-memory one while Redis is down.</returns>
	public static RateLimitPartition<string> Partition(HttpContext context)
	{
		// The policy name keeps the counter apart from those of the module APIs, which use the same Redis.
		var counterKey = $"{PolicyName}:{PartitionKey(context)}";
		var redis = context.RequestServices.GetRequiredService<IConnectionMultiplexer>();
		if (redis.IsConnected)
		{
			return RedisRateLimitPartition.GetSlidingWindowRateLimiter(counterKey, _ => new RedisSlidingWindowRateLimiterOptions
			{
				PermitLimit = PermitLimit,
				Window = Window,
				ConnectionMultiplexerFactory = () => redis,
			});
		}

		return RateLimitPartition.GetSlidingWindowLimiter(LocalKeyPrefix + counterKey, _ =>
		{
			var logger = context.RequestServices.GetService<ILoggerFactory>()?.CreateLogger(typeof(McpRateLimit).FullName!);
			if (logger is not null) LogRedisUnavailable(logger);
			return new SlidingWindowRateLimiterOptions { PermitLimit = PermitLimit, Window = Window, SegmentsPerWindow = 6, QueueLimit = 0 };
		});
	}

	/// <summary>Resolves the partition key — subject claim, then remote IP, then "anonymous".</summary>
	/// <param name="context">Inbound request.</param>
	/// <returns>Stable per-user/per-IP key.</returns>
	public static string PartitionKey(HttpContext context) =>
		context.User?.FindFirstValue("sub")
			?? context.Connection.RemoteIpAddress?.ToString()
			?? "anonymous";

	[LoggerMessage(Level = LogLevel.Warning, Message = "Redis is disconnected: the MCP rate limit counts in memory on this replica")]
	private static partial void LogRedisUnavailable(ILogger logger);
}
