using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SmartSolutionsLab.Yumney.ServiceDefaults;

namespace SmartSolutionsLab.Yumney.Gateway.Session;

public static class SessionServiceCollectionExtensions
{
	/// <summary>How long an unused session is kept. Without "remember me" Keycloak ends it earlier by refusing the refresh token.</summary>
	private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);

	/// <summary>Signs users in at Keycloak on the server and gives the browser an HttpOnly cookie (ADR 0004).</summary>
	/// <param name="services">Service collection.</param>
	/// <param name="configuration">Configuration the realm URL is resolved from.</param>
	/// <param name="environment">Host environment; Development allows plain HTTP.</param>
	/// <returns>The service collection for chaining.</returns>
	public static IServiceCollection AddBrowserSession(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
	{
		services.AddMemoryCache();
		services.TryAddSingleton(TimeProvider.System);
		services.AddSingleton<ITicketStore, DistributedTicketStore>();
		services.AddSingleton<SessionTokenRefresher>();
		services.AddSingleton<SessionTokenRevoker>();
		services.AddSingleton<SessionTokenTransform>();

		services.AddAuthentication()
			.AddCookie(SessionDefaults.CookieScheme, options => ConfigureCookie(options, environment))
			.AddOpenIdConnect(SessionDefaults.LoginScheme, options => ConfigureLogin(options, configuration, environment));

		services.AddOptions<CookieAuthenticationOptions>(SessionDefaults.CookieScheme)
			.Configure<ITicketStore, SessionTokenRefresher>((options, store, refresher) =>
			{
				options.SessionStore = store;
				options.Events.OnValidatePrincipal = refresher.ValidateAsync;
			});

		return services;
	}

	private static void ConfigureCookie(CookieAuthenticationOptions options, IHostEnvironment environment)
	{
		// Browsers accept the __Host- prefix only for this exact host over HTTPS, so no
		// neighbouring subdomain can plant a session. Local runs use plain HTTP.
		options.Cookie.Name = environment.IsDevelopment() ? "yumney-session" : "__Host-yumney-session";
		options.Cookie.SecurePolicy = SecurePolicy(environment);
		options.Cookie.SameSite = SameSiteMode.Lax;
		options.Cookie.HttpOnly = true;
		options.Cookie.Path = "/";
		options.ExpireTimeSpan = SessionLifetime;
		options.SlidingExpiration = true;
	}

	private static void ConfigureLogin(OpenIdConnectOptions options, IConfiguration configuration, IHostEnvironment environment)
	{
		options.SignInScheme = SessionDefaults.CookieScheme;
		options.Authority = KeycloakDefaults.RealmUrl(configuration);
		options.ClientId = KeycloakDefaults.WebClientId;
		options.CallbackPath = SessionDefaults.CallbackPath;
		options.ResponseType = OpenIdConnectResponseType.Code;
		options.ResponseMode = OpenIdConnectResponseMode.Query;
		options.UsePkce = true;
		options.SaveTokens = true;
		options.MapInboundClaims = false;

		options.Scope.Clear();
		foreach (var scope in new[] { KeycloakDefaults.ScopeOpenId, KeycloakDefaults.ScopeProfile, "email", "roles" }) options.Scope.Add(scope);

		// Keycloak answers with a normal redirect, so the short-lived login cookies need no SameSite=None.
		foreach (var cookie in new[] { options.CorrelationCookie, options.NonceCookie })
		{
			cookie.SameSite = SameSiteMode.Lax;
			cookie.SecurePolicy = SecurePolicy(environment);
		}

		options.Events = new SessionLoginEvents();

		if (environment.IsDevelopment())
		{
			options.RequireHttpsMetadata = false;
			options.TokenValidationParameters.ValidateIssuer = false;
			options.BackchannelHttpHandler = new HttpClientHandler
			{
				ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
			};
		}
	}

	private static CookieSecurePolicy SecurePolicy(IHostEnvironment environment) =>
		environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
}
