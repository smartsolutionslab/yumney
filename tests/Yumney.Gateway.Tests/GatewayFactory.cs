using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SmartSolutionsLab.Yumney.Gateway.Session;
using Yarp.ReverseProxy.Forwarder;

namespace SmartSolutionsLab.Yumney.Gateway.Tests;

/// <summary>
/// Runs the gateway with its shipped configuration. Requests to the hosts behind it end in
/// <see cref="Destination"/>, which answers with the address it was called on.
/// </summary>
public sealed class GatewayFactory : WebApplicationFactory<Program>
{
	public DestinationHandler Destination { get; } = new();

	public FakeKeycloak Keycloak { get; } = new();

	public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

	/// <summary>A browser: keeps cookies, does not follow redirects, uses HTTPS.</summary>
	/// <returns>The client.</returns>
	public HttpClient CreateBrowser() =>
		CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://yumney.test") });

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		builder.UseEnvironment("Staging");
		builder.UseSetting("ConnectionStrings:redis", "localhost");
		builder.UseSetting("ConnectionStrings:keycloak", "https://keycloak.test");
		builder.ConfigureTestServices(services =>
		{
			services.AddSingleton<IForwarderHttpClientFactory>(new StubHttpClientFactory(Destination));
			services.AddSingleton<IDistributedCache, MemoryDistributedCache>();
			services.AddDataProtection().UseEphemeralDataProtectionProvider();
			services.AddSingleton<TimeProvider>(Clock);
			services.PostConfigure<OpenIdConnectOptions>(SessionDefaults.LoginScheme, options =>
			{
				options.Backchannel = new HttpClient(Keycloak, disposeHandler: false);
				options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(FakeKeycloak.Configuration);
				options.TokenValidationParameters.SignatureValidator = (token, _) => new JsonWebToken(token);
				options.TokenValidationParameters.ValidateLifetime = false;
			});
		});
	}

	public sealed class DestinationHandler : HttpMessageHandler
	{
		public HttpRequestMessage? LastRequest { get; private set; }

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			LastRequest = request;
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(request.RequestUri!.Host) });
		}
	}

	private sealed class StubHttpClientFactory(DestinationHandler destination) : IForwarderHttpClientFactory
	{
		public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context) => new(destination, disposeHandler: false);
	}
}
