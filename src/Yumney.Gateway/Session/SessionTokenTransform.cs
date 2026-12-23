using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using Yarp.ReverseProxy.Transforms;

namespace SmartSolutionsLab.Yumney.Gateway.Session;

/// <summary>
/// Turns the session cookie into the bearer token the module hosts expect. Requests that bring
/// their own Authorization header (MCP clients, tests) are passed on unchanged.
/// </summary>
/// <param name="cookieOptions">Name of the session cookie.</param>
/// <param name="refresher">Knows whether the token is still valid.</param>
public sealed class SessionTokenTransform(IOptionsMonitor<CookieAuthenticationOptions> cookieOptions, SessionTokenRefresher refresher)
{
	public async ValueTask ApplyAsync(RequestTransformContext context)
	{
		var request = context.HttpContext.Request;
		var cookieName = cookieOptions.Get(SessionDefaults.CookieScheme).Cookie.Name!;
		var hasSession = request.Cookies.ContainsKey(cookieName);
		if (hasSession) RemoveSessionCookie(context.ProxyRequest, request.Cookies, cookieName);

		if (!hasSession
			|| !request.Path.StartsWithSegments("/api")
			|| request.Headers.ContainsKey("Authorization")
			|| !request.Headers.ContainsKey(SessionDefaults.RequestHeader))
		{
			return;
		}

		var session = await context.HttpContext.AuthenticateAsync(SessionDefaults.CookieScheme);
		if (!session.Succeeded) return;

		if (refresher.IsExpired(session.Properties))
		{
			// Keycloak is unreachable. A 401 from the module would sign the user out for no reason.
			context.HttpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
			return;
		}

		context.ProxyRequest.Headers.Authorization = new("Bearer", session.Properties.GetTokenValue(SessionDefaults.AccessToken));
	}

	private static void RemoveSessionCookie(HttpRequestMessage proxyRequest, IRequestCookieCollection cookies, string cookieName)
	{
		proxyRequest.Headers.Remove("Cookie");
		var others = cookies.Where(cookie => cookie.Key != cookieName).Select(cookie => $"{cookie.Key}={cookie.Value}").ToArray();
		if (others.Length > 0) proxyRequest.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", others));
	}
}
