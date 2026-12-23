using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace SmartSolutionsLab.Yumney.Gateway.Tests;

/// <summary>Token endpoint of a realm. Every answer carries a new access token: access-1, access-2 and so on.</summary>
public sealed class FakeKeycloak : HttpMessageHandler
{
	private int issued;

	public static OpenIdConnectConfiguration Configuration { get; } = new()
	{
		Issuer = "https://keycloak.test/realms/yumney",
		AuthorizationEndpoint = "https://keycloak.test/auth",
		TokenEndpoint = "https://keycloak.test/token",
		EndSessionEndpoint = "https://keycloak.test/logout",
		RevocationEndpoint = "https://keycloak.test/revoke",
	};

	public HttpStatusCode RefreshStatus { get; set; } = HttpStatusCode.OK;

	public HttpStatusCode RevocationStatus { get; set; } = HttpStatusCode.OK;

	public List<Dictionary<string, string>> Revocations { get; } = [];

	/// <summary>Gets or sets a task the next answers wait for.</summary>
	public Task Delay { get; set; } = Task.CompletedTask;

	public List<Dictionary<string, string>> Requests { get; } = [];

	/// <summary>Gets or sets the nonce of the running login, echoed in the ID token.</summary>
	public string? Nonce { get; set; }

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken))
			.ToDictionary(field => field.Key, field => field.Value.ToString());
		if (request.RequestUri!.AbsolutePath == "/revoke")
		{
			Revocations.Add(form);
			return new HttpResponseMessage(RevocationStatus);
		}

		lock (Requests) Requests.Add(form);

		await Delay;
		if (form["grant_type"] == "refresh_token" && RefreshStatus != HttpStatusCode.OK) return new HttpResponseMessage(RefreshStatus);

		var number = Interlocked.Increment(ref issued);
		return new HttpResponseMessage(HttpStatusCode.OK)
		{
			Content = JsonContent.Create(new
			{
				access_token = $"access-{number}",
				refresh_token = $"refresh-{number}",
				id_token = IdToken(),
				token_type = "Bearer",
				expires_in = 3600,
			}),
		};
	}

	private static string Encode(string json) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(json));

	private string IdToken()
	{
		var claims = new Dictionary<string, object?>
		{
			["iss"] = Configuration.Issuer,
			["aud"] = "yumney-web",
			["sub"] = "user-1",
			["email"] = "anna@example.test",
			["preferred_username"] = "anna",
			["realm_access"] = new { roles = new[] { "user" } },
			["iat"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
			["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
			["nonce"] = Nonce,
		};
		return $"{Encode("""{"alg":"none"}""")}.{Encode(JsonSerializer.Serialize(claims))}.";
	}
}
