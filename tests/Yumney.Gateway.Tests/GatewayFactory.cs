using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Yarp.ReverseProxy.Forwarder;

namespace SmartSolutionsLab.Yumney.Gateway.Tests;

/// <summary>
/// Runs the gateway with its shipped configuration. Requests to the hosts behind it end in
/// <see cref="Destination"/>, which answers with the address it was called on.
/// </summary>
public sealed class GatewayFactory : WebApplicationFactory<Program>
{
	public DestinationHandler Destination { get; } = new();

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		builder.UseEnvironment("Staging");
		builder.ConfigureTestServices(services =>
			services.AddSingleton<IForwarderHttpClientFactory>(new StubHttpClientFactory(Destination)));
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
