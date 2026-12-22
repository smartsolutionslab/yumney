using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using SmartSolutionsLab.Yumney.ServiceDefaults;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.Web;

public class KeycloakAuthenticationExtensionsTests
{
	private const string RealmUrl = "https://keycloak.example.com/realms/yumney";

	[Theory]
	[InlineData("Staging")]
	[InlineData("Production")]
	public void AddKeycloakJwtBearer_OutsideDevelopment_ValidatesIssuerAndRequiresHttps(string environmentName)
	{
		var options = ResolveOptions(environmentName);

		options.Authority.Should().Be(RealmUrl);
		options.Audience.Should().Be("yumney-api");
		options.RequireHttpsMetadata.Should().BeTrue();
		options.TokenValidationParameters.ValidateIssuer.Should().BeTrue();
		options.TokenValidationParameters.ValidIssuer.Should().Be(RealmUrl);
		options.BackchannelHttpHandler.Should().BeNull("certificates must be validated outside Development");
	}

	[Fact]
	public void AddKeycloakJwtBearer_InDevelopment_AcceptsPlainHttpAndSelfSignedCertificates()
	{
		var options = ResolveOptions("Development");

		options.Authority.Should().Be(RealmUrl);
		options.Audience.Should().Be("yumney-api");
		options.RequireHttpsMetadata.Should().BeFalse();
		options.TokenValidationParameters.ValidateIssuer.Should().BeFalse();
		options.BackchannelHttpHandler.Should().NotBeNull();
	}

	[Fact]
	public void AddKeycloakJwtBearer_WithHostSpecificConfiguration_AppliesItLast()
	{
		var events = new JwtBearerEvents();

		var options = ResolveOptions("Production", bearer => bearer.Events = events);

		options.Events.Should().BeSameAs(events);
	}

	private static JwtBearerOptions ResolveOptions(string environmentName, Action<JwtBearerOptions>? configure = null)
	{
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:keycloak"] = "https://keycloak.example.com" })
			.Build();
		var environment = Substitute.For<IHostEnvironment>();
		environment.EnvironmentName.Returns(environmentName);

		var services = new ServiceCollection();
		services.AddLogging();
		services.AddKeycloakJwtBearer(configuration, environment, configure);

		using var provider = services.BuildServiceProvider();
		return provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
	}
}
