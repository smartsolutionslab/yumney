using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SmartSolutionsLab.Yumney.ServiceDefaults;

public static class KeycloakAuthenticationExtensions
{
	/// <summary>
	/// Validates JWT bearer tokens against the Aspire-provisioned Keycloak realm.
	/// Shared by the module hosts and the MCP server so both accept the same tokens.
	/// </summary>
	/// <param name="services">Service collection.</param>
	/// <param name="configuration">Configuration the realm URL is resolved from.</param>
	/// <param name="environment">Host environment — Development relaxes HTTPS and issuer checks.</param>
	/// <param name="configure">Host-specific additions, applied last.</param>
	/// <returns>The service collection for chaining.</returns>
	public static IServiceCollection AddKeycloakJwtBearer(
		this IServiceCollection services,
		IConfiguration configuration,
		IHostEnvironment environment,
		Action<JwtBearerOptions>? configure = null)
	{
		services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
			.AddJwtBearer(options =>
			{
				var realmUrl = KeycloakDefaults.RealmUrl(configuration);
				options.Authority = realmUrl;
				options.Audience = KeycloakDefaults.Audience;

				if (environment.IsDevelopment())
				{
					RelaxForDevelopment(options);
				}
				else
				{
					options.TokenValidationParameters.ValidIssuer = realmUrl;
				}

				configure?.Invoke(options);
			});

		services.AddAuthorization();
		return services;
	}

	// The Aspire Keycloak's discovery-doc issuer can differ from the URL we call
	// (container hostname vs localhost), and it runs on plain HTTP or, since Aspire
	// 13.3.3, on HTTPS with a self-signed cert that OIDC discovery would reject.
	private static void RelaxForDevelopment(JwtBearerOptions options)
	{
		options.RequireHttpsMetadata = false;
		options.TokenValidationParameters.ValidateIssuer = false;
		options.BackchannelHttpHandler = new HttpClientHandler
		{
			ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
		};
	}
}
