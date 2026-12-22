using System.Net.Http.Headers;

namespace SmartSolutionsLab.Yumney.Users.Infrastructure.Services;

/// <summary>Puts the service account's bearer token on every request to the Keycloak admin API.</summary>
/// <param name="tokenProvider">Source of the service account token.</param>
public sealed class KeycloakAuthenticationHandler(KeycloakTokenProvider tokenProvider) : DelegatingHandler
{
	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var token = await tokenProvider.GetTokenAsync(cancellationToken);
		if (token is not string accessToken) throw new KeycloakTokenUnavailableException();

		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
		return await base.SendAsync(request, cancellationToken);
	}
}
