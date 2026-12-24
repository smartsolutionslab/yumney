using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartSolutionsLab.Yumney.Users.Application.Interfaces;
using SmartSolutionsLab.Yumney.Users.Infrastructure.Services;

namespace SmartSolutionsLab.Yumney.Users.Infrastructure;

public static class KeycloakAdminServiceCollectionExtensions
{
	public static IServiceCollection AddKeycloakAdmin(this IServiceCollection services, IConfiguration configuration)
	{
		services.AddOptions<KeycloakOptions>()
			.Bind(configuration.GetSection(KeycloakOptions.SectionName))
			.ValidateDataAnnotations()
			.ValidateOnStart();

		services.AddHttpClient<KeycloakTokenProvider>(UseKeycloakAddress)
			.ConfigurePrimaryHttpMessageHandler(CreateKeycloakHandler)
			.AddStandardResilienceHandler();

		// The token goes on before the resilience handler, so retries of an admin
		// call reuse it and a failed token request is not retried twice.
		services.AddTransient<KeycloakAuthenticationHandler>();
		services.AddHttpClient<IKeycloakAdminService, KeycloakAdminService>(UseKeycloakAddress)
			.ConfigurePrimaryHttpMessageHandler(CreateKeycloakHandler)
			.AddHttpMessageHandler<KeycloakAuthenticationHandler>()
			.AddStandardResilienceHandler();

		return services;
	}

	// Drop the _http endpoint-name prefix: Aspire 13.3.3 may publish Keycloak
	// under the "https" endpoint name in dev (HTTPS upgrade), and the prefix
	// would only match an "http"-named endpoint. The bare service name lets
	// service discovery pick whichever scheme is published.
	private static void UseKeycloakAddress(HttpClient client) => client.BaseAddress = new Uri("https+http://keycloak");

	private static HttpClientHandler CreateKeycloakHandler(IServiceProvider services)
	{
		var handler = new HttpClientHandler();
		if (services.GetRequiredService<IHostEnvironment>().IsDevelopment())
		{
			// Aspire dev cert is self-signed; admin calls would otherwise fail TLS.
			handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
		}

		return handler;
	}
}
