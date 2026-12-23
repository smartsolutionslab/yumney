using System.Net;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Session;

/// <summary>
/// Keeps cookies like a browser, which also sends Secure cookies to http://localhost.
/// Keycloak marks its login cookies Secure there, and <see cref="CookieContainer"/> alone would hold them back.
/// Redirects are not followed.
/// </summary>
internal sealed class LocalhostCookieHandler() : DelegatingHandler(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
{
	// With "Version", CookieContainer would answer in a format no browser uses.
	private static readonly string[] IgnoredAttributes = ["Secure", "Version=1"];

	private readonly CookieContainer cookies = new();

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		var address = request.RequestUri!;
		var header = cookies.GetCookieHeader(address);
		if (header.Length > 0) request.Headers.Add("Cookie", header);

		var response = await base.SendAsync(request, cancellationToken);
		if (!response.Headers.TryGetValues("Set-Cookie", out var received)) return response;

		foreach (var cookie in received)
		{
			var attributes = cookie.Split(';', StringSplitOptions.TrimEntries).Where(part => !IgnoredAttributes.Contains(part, StringComparer.OrdinalIgnoreCase));
			cookies.SetCookies(address, string.Join("; ", attributes));
		}

		return response;
	}
}
