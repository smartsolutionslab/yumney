using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.WebUtilities;
using SmartSolutionsLab.Yumney.Gateway.Session;
using Xunit;

namespace SmartSolutionsLab.Yumney.Gateway.Tests;

public sealed class GatewaySessionTests : IDisposable
{
	private const string ApiPath = "/api/v1/recipes";

	private readonly GatewayFactory factory = new();
	private readonly HttpClient browser;

	public GatewaySessionTests()
	{
		browser = factory.CreateBrowser();
	}

	public void Dispose() => factory.Dispose();

	[Fact]
	public async Task Login_RedirectsToKeycloakWithPkce()
	{
		var response = await browser.GetAsync("/session/login");

		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		response.Headers.Location!.GetLeftPart(UriPartial.Path).Should().Be("https://keycloak.test/auth");
		var query = QueryHelpers.ParseQuery(response.Headers.Location.Query);
		query["client_id"].ToString().Should().Be("yumney-web");
		query["redirect_uri"].ToString().Should().Be("https://yumney.test/session/callback");
		query["code_challenge_method"].ToString().Should().Be("S256");
		query.Should().NotContainKey("kc_action");
	}

	[Fact]
	public async Task Login_ToChangePassword_AsksKeycloakForIt()
	{
		var response = await browser.GetAsync("/session/login?changePassword=true");

		QueryHelpers.ParseQuery(response.Headers.Location!.Query)["kc_action"].ToString().Should().Be("UPDATE_PASSWORD");
	}

	[Theory]
	[InlineData("/recipes?sort=name", "/recipes?sort=name")]
	[InlineData("https://evil.test", "/")]
	[InlineData("//evil.test", "/")]
	[InlineData("/\\evil.test", "/")]
	[InlineData("", "/")]
	public async Task Callback_ReturnsOnlyToPagesOfTheApp(string returnUrl, string expected)
	{
		var response = await SignInAsync($"returnUrl={Uri.EscapeDataString(returnUrl)}");

		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		response.Headers.Location!.OriginalString.Should().Be(expected);
	}

	[Theory]
	[InlineData("remember=false", false)]
	[InlineData("remember=true", true)]
	public async Task Callback_SetsAProtectedCookieWithoutTokens(string query, bool persistent)
	{
		var response = await SignInAsync(query);

		var cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-yumney-session=", StringComparison.Ordinal));
		cookie.Should().ContainAll("; secure", "; httponly", "; samesite=lax", "; path=/");
		cookie.Should().NotContain("domain=");
		cookie.Contains("expires=", StringComparison.Ordinal).Should().Be(persistent);
		cookie.Length.Should().BeLessThan(1000, "it refers to the session instead of containing the tokens");
	}

	[Fact]
	public async Task Callback_WithoutALogin_OffersTheLoginAgain()
	{
		var response = await browser.GetAsync("/session/callback?error=access_denied&state=unknown");

		response.Headers.Location!.OriginalString.Should().Be("/auth/login");
	}

	[Fact]
	public async Task Session_WithoutLogin_HasNoUser()
	{
		var session = await browser.GetFromJsonAsync<JsonElement>("/session");

		session.GetProperty("user").ValueKind.Should().Be(JsonValueKind.Null);
	}

	[Fact]
	public async Task Session_AfterLogin_NamesTheUserButNoToken()
	{
		await SignInAsync();

		var response = await browser.GetAsync("/session");

		response.Headers.CacheControl!.NoStore.Should().BeTrue();
		var body = await response.Content.ReadAsStringAsync();
		body.Should().Be("""{"user":{"sub":"user-1","email":"anna@example.test","preferredUsername":"anna","roles":["user"]}}""");
	}

	[Fact]
	public async Task ApiCall_WithSession_CarriesTheTokenButNotTheCookie()
	{
		await SignInAsync();

		await CallApiAsync();

		var forwarded = factory.Destination.LastRequest!;
		forwarded.Headers.Authorization!.ToString().Should().Be("Bearer access-1");
		forwarded.Headers.TryGetValues("Cookie", out _).Should().BeFalse();
	}

	// Another site can make the browser send the cookie, but not the header.
	[Fact]
	public async Task ApiCall_WithoutTheRequestHeader_IsAnonymous()
	{
		await SignInAsync();

		await browser.GetAsync(ApiPath);

		factory.Destination.LastRequest!.Headers.Authorization.Should().BeNull();
		factory.Destination.LastRequest.Headers.TryGetValues("Cookie", out _).Should().BeFalse();
	}

	[Fact]
	public async Task ApiCall_WithItsOwnToken_KeepsIt()
	{
		await SignInAsync();

		await CallApiAsync(request => request.Headers.Authorization = new("Bearer", "own"));

		factory.Destination.LastRequest!.Headers.Authorization!.Parameter.Should().Be("own");
	}

	[Fact]
	public async Task ApiCall_WhenTheTokenExpires_RefreshesItOnce()
	{
		await SignInAsync();
		factory.Clock.Advance(TimeSpan.FromMinutes(59.5));
		var answer = new TaskCompletionSource();
		factory.Keycloak.Delay = answer.Task;

		var calls = Enumerable.Range(0, 50).Select(_ => Task.Run(() => CallApiAsync())).ToArray();
		await Task.Delay(100);
		answer.SetResult();
		await Task.WhenAll(calls);
		await CallApiAsync();

		factory.Destination.LastRequest!.Headers.Authorization!.Parameter.Should().Be("access-2");
		var refresh = factory.Keycloak.Requests.Should().ContainSingle(request => request["grant_type"] == "refresh_token").Subject;
		refresh["refresh_token"].Should().Be("refresh-1");
		refresh["client_id"].Should().Be("yumney-web");
	}

	[Fact]
	public async Task ApiCall_AfterARefresh_UsesTheNewRefreshTokenNextTime()
	{
		await SignInAsync();
		factory.Clock.Advance(TimeSpan.FromMinutes(61));
		await CallApiAsync();
		factory.Clock.Advance(TimeSpan.FromMinutes(61));

		await CallApiAsync();

		factory.Destination.LastRequest!.Headers.Authorization!.Parameter.Should().Be("access-3");
		factory.Keycloak.Requests[^1]["refresh_token"].Should().Be("refresh-2");
	}

	[Fact]
	public async Task ApiCall_WhenKeycloakEndedTheSession_SignsOut()
	{
		await SignInAsync();
		factory.Clock.Advance(TimeSpan.FromMinutes(61));
		factory.Keycloak.RefreshStatus = HttpStatusCode.BadRequest;

		await CallApiAsync();

		factory.Destination.LastRequest!.Headers.Authorization.Should().BeNull();
		var session = await browser.GetFromJsonAsync<JsonElement>("/session");
		session.GetProperty("user").ValueKind.Should().Be(JsonValueKind.Null);
	}

	[Fact]
	public async Task ApiCall_WhileKeycloakIsDown_KeepsTheSession()
	{
		await SignInAsync();
		factory.Clock.Advance(TimeSpan.FromMinutes(61));
		factory.Keycloak.RefreshStatus = HttpStatusCode.InternalServerError;

		(await CallApiAsync()).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

		factory.Keycloak.RefreshStatus = HttpStatusCode.OK;
		(await CallApiAsync()).StatusCode.Should().Be(HttpStatusCode.OK);
		factory.Destination.LastRequest!.Headers.Authorization!.Parameter.Should().Be("access-2");
	}

	[Fact]
	public async Task Logout_EndsBothSessions()
	{
		await SignInAsync();
		using var request = new HttpRequestMessage(HttpMethod.Post, "/session/logout");
		request.Headers.Add(SessionDefaults.RequestHeader, "1");

		var response = await browser.SendAsync(request);

		var logoutUrl = new Uri((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("logoutUrl").GetString()!);
		logoutUrl.GetLeftPart(UriPartial.Path).Should().Be("https://keycloak.test/logout");
		var query = QueryHelpers.ParseQuery(logoutUrl.Query);
		query["post_logout_redirect_uri"].ToString().Should().Be("https://yumney.test/session/signed-out");
		query["id_token_hint"].ToString().Should().NotBeEmpty();

		await CallApiAsync();
		factory.Destination.LastRequest!.Headers.Authorization.Should().BeNull();
	}

	[Fact]
	public async Task Logout_WithoutTheRequestHeader_IsRefused()
	{
		var response = await browser.PostAsync("/session/logout", null);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task TestLogin_IsNotAvailable()
	{
		var response = await browser.PostAsJsonAsync("/session/test-login", new { accessToken = "x", expiresIn = 60 });

		(await response.Content.ReadAsStringAsync()).Should().Be("shell", "the request falls through to the web app");
	}

	private async Task<HttpResponseMessage> CallApiAsync(Action<HttpRequestMessage>? configure = null)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, ApiPath);
		request.Headers.Add(SessionDefaults.RequestHeader, "1");
		configure?.Invoke(request);
		return await browser.SendAsync(request);
	}

	private async Task<HttpResponseMessage> SignInAsync(string query = "")
	{
		var login = await browser.GetAsync($"/session/login?{query}");
		var parameters = QueryHelpers.ParseQuery(login.Headers.Location!.Query);
		factory.Keycloak.Nonce = parameters["nonce"];
		return await browser.GetAsync($"/session/callback?code=code&state={Uri.EscapeDataString(parameters["state"]!)}");
	}
}
