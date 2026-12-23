using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace SmartSolutionsLab.Yumney.Gateway.Session;

/// <summary>
/// Tells Keycloak that the refresh token of a remembered session is no longer needed. Such a token
/// belongs to an offline session, which Keycloak's own logout leaves alone.
/// </summary>
/// <param name="loginOptions">Keycloak endpoints and client.</param>
/// <param name="logger">Logger for failed revocations.</param>
#pragma warning disable SA1601
public sealed partial class SessionTokenRevoker(IOptionsMonitor<OpenIdConnectOptions> loginOptions, ILogger<SessionTokenRevoker> logger)
{
	public async Task RevokeAsync(AuthenticationProperties? properties)
	{
		if (properties is not { IsPersistent: true } || properties.GetTokenValue(SessionDefaults.RefreshToken) is not { } refreshToken) return;

		try
		{
			var options = loginOptions.Get(SessionDefaults.LoginScheme);
			var endpoints = await options.ConfigurationManager!.GetConfigurationAsync(CancellationToken.None);
			using var content = new FormUrlEncodedContent(new Dictionary<string, string>
			{
				["client_id"] = options.ClientId!,
				["token"] = refreshToken,
				["token_type_hint"] = SessionDefaults.RefreshToken,
			});

			using var response = await options.Backchannel.PostAsync(endpoints.RevocationEndpoint, content);
			response.EnsureSuccessStatusCode();
		}
		catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or TaskCanceledException)
		{
			// The user is signed out here either way, and nobody else holds the token.
			LogRevocationFailed(exception);
		}
	}

	[LoggerMessage(Level = LogLevel.Warning, Message = "The refresh token of a session could not be revoked")]
	private partial void LogRevocationFailed(Exception exception);
}
