using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using SmartSolutionsLab.Yumney.Users.Application.Commands;
using SmartSolutionsLab.Yumney.Users.Application.Interfaces;
using SmartSolutionsLab.Yumney.Users.Domain.AppUserProfile;
using Xunit;

namespace SmartSolutionsLab.Yumney.Users.Infrastructure.Tests;

public class KeycloakAdminServiceCollectionExtensionsTests
{
	private const string TokenPath = "/realms/yumney/protocol/openid-connect/token";

	private static readonly KeycloakUserId User = KeycloakUserId.From("user-123");

	[Fact]
	public async Task AdminRequest_CarriesServiceAccountToken()
	{
		var keycloak = new RecordingKeycloak(HttpStatusCode.OK);
		await using var provider = BuildProvider(keycloak);

		var result = await provider.GetRequiredService<IKeycloakAdminService>().DeleteUserAsync(User);

		result.ShouldSucceed();
		keycloak.Requests.Should().Equal(
			(TokenPath, null),
			("/admin/realms/yumney/users/user-123", "Bearer fake-token"));
	}

	[Fact]
	public async Task AdminRequest_TokenRejected_IsNeverSent()
	{
		var keycloak = new RecordingKeycloak(HttpStatusCode.Unauthorized);
		await using var provider = BuildProvider(keycloak);

		var result = await provider.GetRequiredService<IKeycloakAdminService>().DeleteUserAsync(User);

		result.ShouldFail().Should().Be(VerificationErrors.IdentityProviderUnavailable);
		keycloak.Requests.Should().Equal((TokenPath, null));
	}

	private static ServiceProvider BuildProvider(RecordingKeycloak keycloak)
	{
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { ["Keycloak:ClientSecret"] = "test-secret" })
			.Build();

		var services = new ServiceCollection();
		services.AddLogging();
		services.AddDistributedMemoryCache();
		services.AddSingleton(Substitute.For<IHostEnvironment>());
		services.AddKeycloakAdmin(configuration);
		services.PostConfigureAll<Microsoft.Extensions.Http.HttpClientFactoryOptions>(options =>
			options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = keycloak));
		return services.BuildServiceProvider();
	}

	private sealed class RecordingKeycloak(HttpStatusCode tokenStatus) : HttpMessageHandler
	{
		public List<(string Path, string? Authorization)> Requests { get; } = [];

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			var path = request.RequestUri!.AbsolutePath;
			Requests.Add((path, request.Headers.Authorization?.ToString()));

			return Task.FromResult(path == TokenPath
				? new HttpResponseMessage(tokenStatus) { Content = JsonContent.Create(new { access_token = "fake-token", expires_in = 300 }) }
				: new HttpResponseMessage(HttpStatusCode.NoContent));
		}
	}
}
