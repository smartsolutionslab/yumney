using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Session;

/// <summary>
/// Signs in like a browser: through the gateway and the real Keycloak login page (ADR 0004).
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public sealed partial class BrowserSessionIntegrationTests(AspireFixture fixture) : IDisposable
{
	private const string RequestHeader = "X-Yumney-Session";

	// The test host moves the gateway to a random port, but Keycloak only knows the usual one.
	private const string PublicHost = "localhost:5100";

	private readonly HttpClient browser = new(new LocalhostCookieHandler())
	{
		BaseAddress = fixture.Gateway.BaseAddress,
	};

	public void Dispose() => browser.Dispose();

	[Fact]
	public async Task Login_ThroughKeycloak_OpensASessionThatReachesTheApi()
	{
		(await CallApiAsync()).Should().Be(HttpStatusCode.Unauthorized);

		await SignInAsync();

		var session = await (await SendToGatewayAsync(HttpMethod.Get, "/session")).Content.ReadFromJsonAsync<JsonElement>();
		session.GetProperty("user").GetProperty("preferredUsername").GetString().Should().Be("testuser");
		(await CallApiAsync()).Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task Logout_AfterLogin_EndsTheSessionInTheGatewayAndInKeycloak()
	{
		await SignInAsync();
		var logout = await (await SendToGatewayAsync(HttpMethod.Post, "/session/logout")).Content.ReadFromJsonAsync<JsonElement>();

		var keycloakAnswer = await browser.GetAsync(logout.GetProperty("logoutUrl").GetString());

		keycloakAnswer.StatusCode.Should().Be(HttpStatusCode.Redirect);
		keycloakAnswer.Headers.Location!.AbsolutePath.Should().Be("/session/signed-out");
		(await CallApiAsync()).Should().Be(HttpStatusCode.Unauthorized);

		var nextLogin = await OpenLoginPageAsync((await SendToGatewayAsync(HttpMethod.Get, "/session/login")).Headers.Location!);
		nextLogin.StatusCode.Should().Be(HttpStatusCode.OK, "Keycloak asks for the password again");
	}

	[GeneratedRegex("""<form[^>]*id="kc-form-login"[^>]*action="([^"]+)""")]
	private static partial Regex LoginFormAction();

	private async Task SignInAsync()
	{
		var login = await SendToGatewayAsync(HttpMethod.Get, "/session/login?returnUrl=/recipes");
		login.StatusCode.Should().Be(HttpStatusCode.Redirect);

		var keycloak = await OpenLoginPageAsync(login.Headers.Location!);
		var page = await keycloak.Content.ReadAsStringAsync();
		var form = LoginFormAction().Match(page);
		if (!form.Success) Assert.Fail($"No login form at {login.Headers.Location}: {keycloak.StatusCode} {page}");

		using var credentials = new FormUrlEncodedContent(new Dictionary<string, string>
		{
			["username"] = "testuser",
			["password"] = "Test1234",
		});
		var accepted = await browser.PostAsync(WebUtility.HtmlDecode(form.Groups[1].Value), credentials);
		accepted.StatusCode.Should().Be(HttpStatusCode.Redirect);

		var callback = await SendToGatewayAsync(HttpMethod.Get, accepted.Headers.Location!.PathAndQuery);
		callback.Headers.Location!.AbsolutePath.Should().Be("/recipes");
	}

	// Keycloak redirects once more, because the gateway announces the login in advance (PAR).
	private async Task<HttpResponseMessage> OpenLoginPageAsync(Uri address)
	{
		var response = await browser.GetAsync(address);
		return response is { StatusCode: HttpStatusCode.Redirect, Headers.Location: { } loginPage } && loginPage.Port == address.Port
			? await browser.GetAsync(loginPage)
			: response;
	}

	private async Task<HttpStatusCode> CallApiAsync()
	{
		var response = await SendToGatewayAsync(HttpMethod.Get, "/api/v1/recipes");
		return response.StatusCode;
	}

	private async Task<HttpResponseMessage> SendToGatewayAsync(HttpMethod method, string path)
	{
		using var request = new HttpRequestMessage(method, path);
		request.Headers.Host = PublicHost;
		request.Headers.Add(RequestHeader, "1");
		return await browser.SendAsync(request);
	}
}
