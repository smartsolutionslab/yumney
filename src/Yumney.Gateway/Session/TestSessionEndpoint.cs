using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.IdentityModel.JsonWebTokens;

namespace SmartSolutionsLab.Yumney.Gateway.Session;

/// <summary>
/// Starts a session from tokens the E2E suite already has, because the CI network cannot
/// drive the Keycloak login page reliably. Mapped only when <c>E2ETests</c> is set, in Development.
/// </summary>
public static class TestSessionEndpoint
{
	public static IEndpointRouteBuilder MapTestSession(this IEndpointRouteBuilder endpoints, IConfiguration configuration, IHostEnvironment environment)
	{
		if (configuration.GetValue<bool>("E2ETests") && environment.IsDevelopment())
		{
			endpoints.MapPost("/session/test-login", Start);
		}

		return endpoints;
	}

	private static IResult Start(TestTokens tokens, TimeProvider timeProvider)
	{
		var claims = new JsonWebToken(tokens.AccessToken).Claims;
		var properties = new AuthenticationProperties { IsPersistent = true };
		properties.StoreTokens(
		[
			new() { Name = SessionDefaults.AccessToken, Value = tokens.AccessToken },
			new() { Name = SessionDefaults.ExpiresAt, Value = SessionTokenRefresher.FormatExpiry(timeProvider.GetUtcNow().AddSeconds(tokens.ExpiresIn)) },
		]);

		return Results.SignIn(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")), properties, SessionDefaults.CookieScheme);
	}

	private sealed record TestTokens(string AccessToken, int ExpiresIn);
}
