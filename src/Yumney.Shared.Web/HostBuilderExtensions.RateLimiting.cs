using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using SmartSolutionsLab.Yumney.ServiceDefaults;

namespace SmartSolutionsLab.Yumney.Shared.Web;

/// <content>
/// Per-policy rate-limit wiring. Three policies share the same Redis-backed
/// partitioning (with an in-memory fallback, see <see cref="FallbackRateLimitPartition"/>)
/// but differ in algorithm (sliding/fixed window) and per-user vs per-IP key derivation.
/// </content>
public static partial class HostBuilderExtensions
{
#pragma warning disable SA1311
	private static readonly RateLimitRule recipeImportRule = new(RateLimitPolicies.RecipeImport, 10, TimeSpan.FromMinutes(1));
	private static readonly RateLimitRule generalApiRule = new(RateLimitPolicies.GeneralApi, 60, TimeSpan.FromMinutes(1));
	private static readonly RateLimitRule anonymousAuthRule = new(RateLimitPolicies.AnonymousAuth, 10, TimeSpan.FromMinutes(1));
#pragma warning restore SA1311

	private static WebApplicationBuilder AddYumneyRateLimiting(this WebApplicationBuilder builder)
	{
		var isE2ETests = builder.Configuration.GetValue<bool>("E2ETests");
		builder.Services.AddRateLimiter(options =>
		{
			options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
			options.AddRecipeImportPolicy(isE2ETests);
			options.AddGeneralApiPolicy(isE2ETests);
			options.AddAnonymousAuthPolicy(isE2ETests);
		});
		return builder;
	}

	private static void AddRecipeImportPolicy(this RateLimiterOptions options, bool isE2ETests) =>
		options.AddPolicy(RateLimitPolicies.RecipeImport, context =>
		{
			if (isE2ETests) return RateLimitPartition.GetNoLimiter("e2e-tests");

			var userId = context.User?.FindFirstValue(KeycloakClaimTypes.Subject) ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
			return FallbackRateLimitPartition.SlidingWindow(context, userId, recipeImportRule);
		});

	private static void AddGeneralApiPolicy(this RateLimiterOptions options, bool isE2ETests) =>
		options.AddPolicy(RateLimitPolicies.GeneralApi, context =>
		{
			if (isE2ETests) return RateLimitPartition.GetNoLimiter("e2e-tests");

			var userId = context.User?.FindFirstValue(KeycloakClaimTypes.Subject) ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
			return FallbackRateLimitPartition.FixedWindow(context, userId, generalApiRule);
		});

	// Anonymous-only — partitions by client IP (resolved via ForwardedHeaders).
	// If RemoteIpAddress is somehow null, the partition key is the literal
	// "unknown" — those requests share a single global bucket of 10/min,
	// which still caps abuse from any path that bypasses the gateway.
	private static void AddAnonymousAuthPolicy(this RateLimiterOptions options, bool isE2ETests) =>
		options.AddPolicy(RateLimitPolicies.AnonymousAuth, context =>
		{
			if (isE2ETests) return RateLimitPartition.GetNoLimiter("e2e-tests");

			var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
			return FallbackRateLimitPartition.SlidingWindow(context, clientIp, anonymousAuthRule);
		});
}
