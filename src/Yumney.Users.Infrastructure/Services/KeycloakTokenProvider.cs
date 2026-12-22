using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Users.Application.Commands;

namespace SmartSolutionsLab.Yumney.Users.Infrastructure.Services;

/// <summary>
/// Fetches the service account token for the Keycloak admin API and shares it
/// across replicas through the distributed cache until shortly before it expires.
/// </summary>
/// <param name="httpClient">Client for the Keycloak token endpoint.</param>
/// <param name="options">Realm and client credentials.</param>
/// <param name="cache">Distributed cache holding the current token.</param>
/// <param name="logger">Logger for failed token requests.</param>
#pragma warning disable SA1303 // Const field names should begin with upper-case letter (editorconfig requires camelCase for private fields)
#pragma warning disable SA1311 // Static readonly fields should begin with upper-case letter (editorconfig requires camelCase for private fields)
#pragma warning disable SA1601
public sealed partial class KeycloakTokenProvider(
	HttpClient httpClient,
	IOptions<KeycloakOptions> options,
	IDistributedCache cache,
	ILogger<KeycloakTokenProvider> logger)
{
	private const string tokenCacheKey = "keycloak:admin:token";

	private static readonly TimeSpan tokenExpiryBuffer = TimeSpan.FromSeconds(30);
	private static readonly TimeSpan minTokenCacheLifetime = TimeSpan.FromSeconds(5);
	private static readonly SemaphoreSlim tokenRefreshGate = new(1, 1);

	public async Task<Result<string>> GetTokenAsync(CancellationToken cancellationToken = default)
	{
		var cachedToken = await cache.GetStringAsync(tokenCacheKey, cancellationToken);
		if (cachedToken.HasValue()) return cachedToken!;

		await tokenRefreshGate.WaitAsync(cancellationToken);
		try
		{
			cachedToken = await cache.GetStringAsync(tokenCacheKey, cancellationToken);
			if (cachedToken.HasValue()) return cachedToken!;

			return await FetchAndCacheTokenAsync(cancellationToken);
		}
		finally
		{
			tokenRefreshGate.Release();
		}
	}

	private async Task<Result<string>> FetchAndCacheTokenAsync(CancellationToken cancellationToken)
	{
		var content = new FormUrlEncodedContent(new Dictionary<string, string>
		{
			["grant_type"] = "client_credentials",
			["client_id"] = options.Value.ClientId,
			["client_secret"] = options.Value.ClientSecret,
		});

		try
		{
			var tokenUrl = $"/realms/{options.Value.Realm}/protocol/openid-connect/token";
			var response = await httpClient.PostAsync(tokenUrl, content, cancellationToken);

			if (!response.IsSuccessStatusCode)
			{
				LogTokenAcquisitionFailed(response.StatusCode);
				return RegistrationErrors.IdentityProviderUnavailable;
			}

			var tokenResponse = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
			if (tokenResponse is null || !tokenResponse.AccessToken.HasValue())
			{
				LogTokenResponseMalformed();
				return RegistrationErrors.IdentityProviderUnavailable;
			}

			var lifetime = TimeSpan.FromSeconds(tokenResponse.ExpiresIn) - tokenExpiryBuffer;
			if (lifetime < minTokenCacheLifetime) lifetime = minTokenCacheLifetime;

			await cache.SetStringAsync(
				tokenCacheKey,
				tokenResponse.AccessToken,
				new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = lifetime },
				cancellationToken);

			return tokenResponse.AccessToken;
		}
		catch (HttpRequestException ex)
		{
			LogTransportError(ex);
			return RegistrationErrors.IdentityProviderUnavailable;
		}
	}

	private sealed record TokenResponse(
		[property: JsonPropertyName("access_token")] string AccessToken,
		[property: JsonPropertyName("expires_in")] int ExpiresIn);

	[LoggerMessage(Level = LogLevel.Error, Message = "Failed to obtain service account token. Status: {StatusCode}")]
	private partial void LogTokenAcquisitionFailed(HttpStatusCode statusCode);

	[LoggerMessage(Level = LogLevel.Error, Message = "Keycloak token endpoint returned a malformed or empty body")]
	private partial void LogTokenResponseMalformed();

	[LoggerMessage(Level = LogLevel.Error, Message = "Keycloak HTTP transport error during token_acquisition")]
	private partial void LogTransportError(Exception ex);
}
