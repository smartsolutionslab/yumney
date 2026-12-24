using Microsoft.AspNetCore.Authentication.JwtBearer;
using SmartSolutionsLab.Yumney.ServiceDefaults;

namespace SmartSolutionsLab.Yumney.Mcp.Server.Auth;

/// <summary>
/// The shared Keycloak JWT bearer wiring plus the OAuth discovery challenge MCP clients need.
/// </summary>
public static class KeycloakAuthExtensions
{
	/// <summary>Add JWT bearer auth pointing at the Aspire-provisioned Keycloak realm.</summary>
	/// <param name="services">Service collection.</param>
	/// <param name="configuration">Configuration source.</param>
	/// <param name="environment">Host environment — controls dev-mode laxity.</param>
	/// <returns>The service collection for chaining.</returns>
	public static IServiceCollection AddKeycloakBearerAuthentication(
		this IServiceCollection services,
		IConfiguration configuration,
		IHostEnvironment environment)
	{
		var realmName = KeycloakDefaults.GetRealm(configuration);
		var publicResourceUrl = configuration.GetValue<string>("McpServer:PublicUrl");

		return services.AddKeycloakJwtBearer(configuration, environment, options =>
			options.Events = new JwtBearerEvents
			{
				OnChallenge = challenge =>
				{
					// Override the default WWW-Authenticate header so MCP clients
					// (Claude.ai, ChatGPT custom GPTs) can find the RFC 9728
					// discovery document from a 401 response alone — see RFC 6750 §3.
					challenge.HandleResponse();
					var discoveryUrl = WwwAuthenticateChallenge.ResolveDiscoveryUrl(challenge.Request, publicResourceUrl);
					var error = challenge.AuthenticateFailure is not null ? "invalid_token" : null;
					challenge.Response.StatusCode = StatusCodes.Status401Unauthorized;
					challenge.Response.Headers.WWWAuthenticate = WwwAuthenticateChallenge.BuildHeader(realmName, discoveryUrl, error);
					return Task.CompletedTask;
				},
			});
	}
}
