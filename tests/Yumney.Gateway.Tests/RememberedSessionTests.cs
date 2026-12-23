using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.WebUtilities;
using SmartSolutionsLab.Yumney.Gateway.Session;
using Xunit;

namespace SmartSolutionsLab.Yumney.Gateway.Tests;

public sealed class RememberedSessionTests : IDisposable
{
	private readonly GatewayFactory factory = new();
	private readonly HttpClient browser;

	public RememberedSessionTests()
	{
		browser = factory.CreateBrowser();
	}

	public void Dispose() => factory.Dispose();

	[Theory]
	[InlineData("remember=true", "openid profile email roles offline_access")]
	[InlineData("remember=false", "openid profile email roles")]
	[InlineData("", "openid profile email roles")]
	public async Task Login_AsksForALongLivedTokenOnlyWhenRemembered(string query, string expected)
	{
		(await RequestedScopeAsync(query)).Should().Be(expected);
	}

	[Theory]
	[InlineData("remember=true", true)]
	[InlineData("remember=false", false)]
	public async Task ChangePassword_KeepsWhetherTheUserIsRemembered(string query, bool remembered)
	{
		await SignInAsync(query);

		(await RequestedScopeAsync("changePassword=true")).Contains("offline_access", StringComparison.Ordinal).Should().Be(remembered);
	}

	[Fact]
	public async Task Logout_WhenRemembered_RevokesTheToken()
	{
		await SignInAsync("remember=true");

		(await LogoutAsync()).StatusCode.Should().Be(HttpStatusCode.OK);

		var revocation = factory.Keycloak.Revocations.Should().ContainSingle().Subject;
		revocation["token"].Should().Be("refresh-1");
		revocation["client_id"].Should().Be("yumney-web");
	}

	[Fact]
	public async Task Logout_WhenNotRemembered_LeavesTheTokenToKeycloak()
	{
		await SignInAsync("remember=false");

		await LogoutAsync();

		factory.Keycloak.Revocations.Should().BeEmpty();
	}

	[Fact]
	public async Task Logout_WhenTheRevocationFails_StillSignsOut()
	{
		await SignInAsync("remember=true");
		factory.Keycloak.RevocationStatus = HttpStatusCode.InternalServerError;

		(await LogoutAsync()).StatusCode.Should().Be(HttpStatusCode.OK);

		(await browser.GetStringAsync("/session")).Should().Be("""{"user":null}""");
	}

	private async Task<string> RequestedScopeAsync(string query)
	{
		var login = await browser.GetAsync($"/session/login?{query}");
		return QueryHelpers.ParseQuery(login.Headers.Location!.Query)["scope"].ToString();
	}

	private async Task<HttpResponseMessage> LogoutAsync()
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, "/session/logout");
		request.Headers.Add(SessionDefaults.RequestHeader, "1");
		return await browser.SendAsync(request);
	}

	private async Task<HttpResponseMessage> SignInAsync(string query)
	{
		var login = await browser.GetAsync($"/session/login?{query}");
		var parameters = QueryHelpers.ParseQuery(login.Headers.Location!.Query);
		factory.Keycloak.Nonce = parameters["nonce"];
		return await browser.GetAsync($"/session/callback?code=code&state={Uri.EscapeDataString(parameters["state"]!)}");
	}
}
