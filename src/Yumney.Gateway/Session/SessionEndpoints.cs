using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using SmartSolutionsLab.Yumney.ServiceDefaults;

namespace SmartSolutionsLab.Yumney.Gateway.Session;

public static class SessionEndpoints
{
	private const string SignedOutPath = "/session/signed-out";

	public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder endpoints)
	{
		endpoints.MapGet("/session", (Delegate)GetSessionAsync);
		endpoints.MapGet("/session/login", LoginAsync);
		endpoints.MapPost("/session/logout", LogoutAsync);
		endpoints.MapGet(SignedOutPath, (HttpContext context) => Results.Redirect(AppLocation(context, "/")));
		return endpoints;
	}

	/// <summary>Address of a page of the web app, which has its own origin when the local dev server runs.</summary>
	/// <param name="context">Current request.</param>
	/// <param name="path">Path within the web app.</param>
	/// <returns>A path, or an absolute URL if the app runs on another origin.</returns>
	public static string AppLocation(HttpContext context, string path)
	{
		var appUrl = context.RequestServices.GetRequiredService<IConfiguration>()[SessionDefaults.AppUrlConfigKey];
		return $"{appUrl?.TrimEnd('/')}{path}";
	}

	private static async Task<IResult> GetSessionAsync(HttpContext context)
	{
		context.Response.Headers.CacheControl = "no-store";
		var session = await context.AuthenticateAsync(SessionDefaults.CookieScheme);
		return Results.Ok(new SessionResponse(session.Succeeded ? SessionUser.From(session.Principal) : null));
	}

	private static async Task<IResult> LoginAsync(HttpContext context, string? returnUrl = null, bool remember = false, bool changePassword = false)
	{
		// Changing the password starts a new session, which stays remembered if the current one is.
		if (changePassword) remember |= (await context.AuthenticateAsync(SessionDefaults.CookieScheme)).Properties?.IsPersistent is true;

		var properties = new AuthenticationProperties
		{
			RedirectUri = AppLocation(context, IsLocalPath(returnUrl) ? returnUrl! : "/"),
			IsPersistent = remember,
		};
		if (changePassword) properties.SetParameter(SessionLoginEvents.KeycloakAction, "UPDATE_PASSWORD");

		return Results.Challenge(properties, [SessionDefaults.LoginScheme]);
	}

	// Answers with the address that ends the Keycloak session too; the app opens it next.
	private static async Task<IResult> LogoutAsync(
		HttpContext context,
		IOptionsMonitor<OpenIdConnectOptions> loginOptions,
		SessionTokenRevoker revoker)
	{
		if (!context.Request.Headers.ContainsKey(SessionDefaults.RequestHeader)) return Results.BadRequest();

		var session = await context.AuthenticateAsync(SessionDefaults.CookieScheme);
		await context.SignOutAsync(SessionDefaults.CookieScheme);
		await revoker.RevokeAsync(session.Properties);

		var keycloak = await loginOptions.Get(SessionDefaults.LoginScheme).ConfigurationManager!.GetConfigurationAsync(context.RequestAborted);
		var parameters = new Dictionary<string, string?>
		{
			["client_id"] = KeycloakDefaults.WebClientId,
			["post_logout_redirect_uri"] = $"{context.Request.Scheme}://{context.Request.Host}{SignedOutPath}",
		};
		if (session.Properties?.GetTokenValue(SessionDefaults.IdToken) is { } idToken) parameters["id_token_hint"] = idToken;

		return Results.Ok(new LogoutResponse(QueryHelpers.AddQueryString(keycloak.EndSessionEndpoint, parameters)));
	}

	// "//host" and "/\host" are other sites to a browser.
	private static bool IsLocalPath(string? url) =>
		url is ['/', ..] && url is not ['/', '/' or '\\', ..] && !url.Any(char.IsControl);

	private sealed record SessionResponse(SessionUser? User);

	private sealed record LogoutResponse(string LogoutUrl);

	private sealed record SessionUser(string Sub, string? Email, string? PreferredUsername, string[] Roles)
	{
		public static SessionUser From(ClaimsPrincipal principal) => new(
			principal.FindFirstValue("sub") ?? string.Empty,
			principal.FindFirstValue("email"),
			principal.FindFirstValue("preferred_username"),
			ReadRoles(principal.FindFirstValue("realm_access")));

		private static string[] ReadRoles(string? realmAccess) =>
			realmAccess is null ? [] : JsonSerializer.Deserialize<RealmAccess>(realmAccess, JsonSerializerOptions.Web)?.Roles ?? [];
	}

	private sealed record RealmAccess(string[]? Roles);
}
