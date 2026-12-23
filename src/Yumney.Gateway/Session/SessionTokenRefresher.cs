using System.Globalization;
using System.Net;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace SmartSolutionsLab.Yumney.Gateway.Session;

/// <summary>
/// Renews the access token of a session shortly before it expires and ends the session
/// when Keycloak no longer accepts its refresh token.
/// </summary>
/// <param name="loginOptions">Keycloak endpoints and client.</param>
/// <param name="recentRefreshes">Refreshes shared by requests that arrive together.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger for failed refreshes.</param>
#pragma warning disable SA1601
public sealed partial class SessionTokenRefresher(
	IOptionsMonitor<OpenIdConnectOptions> loginOptions,
	IMemoryCache recentRefreshes,
	TimeProvider timeProvider,
	ILogger<SessionTokenRefresher> logger)
{
	private static readonly TimeSpan RefreshBefore = TimeSpan.FromMinutes(1);

	// The renewed session is saved when the response starts, which can take a while for an
	// import. Until then other requests still arrive with the old refresh token.
	private static readonly TimeSpan ShareRefreshFor = TimeSpan.FromMinutes(2);

	private readonly Lock refreshLock = new();

	public static string FormatExpiry(DateTimeOffset expiresAt) => expiresAt.ToString("o", CultureInfo.InvariantCulture);

	public async Task ValidateAsync(CookieValidatePrincipalContext context)
	{
		if (!ExpiresWithin(context.Properties, RefreshBefore)) return;

		var refreshToken = context.Properties.GetTokenValue(SessionDefaults.RefreshToken);
		var refresh = refreshToken is null ? Refresh.Rejected : await RefreshOnceAsync(refreshToken);

		if (refresh.IsRejected)
		{
			context.RejectPrincipal();
			await context.HttpContext.SignOutAsync(SessionDefaults.CookieScheme);
			return;
		}

		if (refresh.Tokens is not { } tokens) return;

		context.Properties.UpdateTokenValue(SessionDefaults.AccessToken, tokens.AccessToken);
		context.Properties.UpdateTokenValue(SessionDefaults.RefreshToken, tokens.RefreshToken ?? refreshToken!);
		if (tokens.IdToken is not null) context.Properties.UpdateTokenValue(SessionDefaults.IdToken, tokens.IdToken);
		context.Properties.UpdateTokenValue(SessionDefaults.ExpiresAt, FormatExpiry(refresh.CompletedAt.AddSeconds(tokens.ExpiresIn)));
		context.ShouldRenew = true;
	}

	public bool IsExpired(AuthenticationProperties properties) => ExpiresWithin(properties, TimeSpan.Zero);

	private bool ExpiresWithin(AuthenticationProperties properties, TimeSpan period) =>
		!DateTimeOffset.TryParse(properties.GetTokenValue(SessionDefaults.ExpiresAt), CultureInfo.InvariantCulture, out var expiresAt)
		|| expiresAt <= timeProvider.GetUtcNow() + period;

	private async Task<Refresh> RefreshOnceAsync(string refreshToken)
	{
		var cacheKey = (typeof(SessionTokenRefresher), refreshToken);
		Task<Refresh> pending;

		// GetOrCreate alone lets two requests that arrive together both create an entry.
		lock (refreshLock)
		{
			pending = recentRefreshes.GetOrCreate(cacheKey, entry =>
			{
				entry.AbsoluteExpirationRelativeToNow = ShareRefreshFor;
				return RequestAsync(refreshToken);
			})!;
		}

		var refresh = await pending;
		if (refresh.IsUnavailable) recentRefreshes.Remove(cacheKey);
		return refresh;
	}

	private async Task<Refresh> RequestAsync(string refreshToken)
	{
		try
		{
			var options = loginOptions.Get(SessionDefaults.LoginScheme);
			var endpoints = await options.ConfigurationManager!.GetConfigurationAsync(CancellationToken.None);
			using var content = new FormUrlEncodedContent(new Dictionary<string, string>
			{
				["grant_type"] = "refresh_token",
				["client_id"] = options.ClientId!,
				["refresh_token"] = refreshToken,
			});

			using var response = await options.Backchannel.PostAsync(endpoints.TokenEndpoint, content);
			if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized) return Refresh.Rejected;

			response.EnsureSuccessStatusCode();
			var tokens = await response.Content.ReadFromJsonAsync<TokenResponse>();
			return new Refresh(tokens, timeProvider.GetUtcNow());
		}
		catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or TaskCanceledException)
		{
			LogRefreshFailed(exception);
			return Refresh.Unavailable;
		}
	}

	[LoggerMessage(Level = LogLevel.Warning, Message = "Keycloak could not be reached to refresh a session")]
	private partial void LogRefreshFailed(Exception exception);

	private sealed record Refresh(TokenResponse? Tokens, DateTimeOffset CompletedAt, bool IsRejected = false)
	{
		public static readonly Refresh Rejected = new(null, default, IsRejected: true);
		public static readonly Refresh Unavailable = new(null, default);

		public bool IsUnavailable => Tokens is null && !IsRejected;
	}

	private sealed record TokenResponse(
		[property: JsonPropertyName("access_token")] string AccessToken,
		[property: JsonPropertyName("refresh_token")] string? RefreshToken,
		[property: JsonPropertyName("id_token")] string? IdToken,
		[property: JsonPropertyName("expires_in")] int ExpiresIn);
}
