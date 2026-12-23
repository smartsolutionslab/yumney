namespace SmartSolutionsLab.Yumney.Gateway.Session;

public static class SessionDefaults
{
	public const string CookieScheme = "session";
	public const string LoginScheme = "keycloak";

	/// <summary>
	/// Header the web app sends with every request. Other sites cannot add it without a CORS
	/// preflight, which the gateway refuses, so the session cookie alone never authorizes a request.
	/// </summary>
	public const string RequestHeader = "X-Yumney-Session";

	/// <summary>Origin of the web app when it differs from the gateway's (local dev server).</summary>
	public const string AppUrlConfigKey = "Session:AppUrl";

	public const string CallbackPath = "/session/callback";

	public const string AccessToken = "access_token";
	public const string RefreshToken = "refresh_token";
	public const string IdToken = "id_token";
	public const string ExpiresAt = "expires_at";
}
