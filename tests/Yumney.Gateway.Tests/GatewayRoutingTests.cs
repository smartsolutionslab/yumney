using System.Net;
using FluentAssertions;
using Xunit;

namespace SmartSolutionsLab.Yumney.Gateway.Tests;

public class GatewayRoutingTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
	[Theory]
	[InlineData("/api/v1/recipes", "recipes-api")]
	[InlineData("/api/v1/recipes/what-can-i-cook", "recipes-api")]
	[InlineData("/api/v1/shopping-lists/merged", "shopping-api")]
	[InlineData("/api/v1/auth/register", "users-api")]
	[InlineData("/api/v1/users/me/profile", "users-api")]
	[InlineData("/api/v1/meal-plans/2026/w/52", "mealplan-api")]
	[InlineData("/mcp", "mcp-server")]
	[InlineData("/.well-known/oauth-protected-resource", "mcp-server")]
	[InlineData("/discovered-capabilities", "mcp-server")]
	[InlineData("/openapi/v1.json", "mcp-server")]
	[InlineData("/", "shell")]
	[InlineData("/recipes", "shell")]
	[InlineData("/assets/i18n/de.json", "shell")]
	public async Task Get_KnownPath_ReachesTheHostBehindIt(string path, string expectedHost)
	{
		var response = await factory.CreateClient().GetAsync(path);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
		(await response.Content.ReadAsStringAsync()).Should().Be(expectedHost);
	}

	// Keycloak has its own public address; browsers only visit it to sign in.
	[Fact]
	public async Task Get_KeycloakPath_IsNotProxiedToKeycloak()
	{
		var response = await factory.CreateClient().GetAsync("/realms/yumney");

		(await response.Content.ReadAsStringAsync()).Should().Be("shell");
	}

	// The MCP server answers with its own CORS headers; a second set would make browsers reject the response.
	[Theory]
	[InlineData("https://claude.ai")]
	[InlineData("http://localhost:4200")]
	public async Task Get_FromAnotherOrigin_AddsNoCorsHeaders(string origin)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, "/mcp");
		request.Headers.Add("Origin", origin);

		var response = await factory.CreateClient().SendAsync(request);

		response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
	}

	[Theory]
	[InlineData("/")]
	[InlineData("/api/v1/recipes")]
	[InlineData("/session")]
	public async Task Get_AnyPath_ForbidsContentTypeSniffing(string path)
	{
		var response = await factory.CreateBrowser().GetAsync(path);

		response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
	}

	[Fact]
	public async Task Get_WithBearerToken_PassesItOn()
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/recipes");
		request.Headers.Authorization = new("Bearer", "token");

		await factory.CreateClient().SendAsync(request);

		factory.Destination.LastRequest!.Headers.Authorization!.Parameter.Should().Be("token");
	}
}
