using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace SmartSolutionsLab.Yumney.Gateway.Session;

/// <summary>Adapts the login redirect to Keycloak and the way back when it fails.</summary>
public sealed class SessionLoginEvents : OpenIdConnectEvents
{
	/// <summary>Keycloak action to run during the login, such as choosing a new password.</summary>
	public const string KeycloakAction = "kc_action";

	/// <summary>Asks for a refresh token that outlives Keycloak's own session (30 days without use).</summary>
	private const string OfflineAccess = "offline_access";

	public override Task RedirectToIdentityProvider(RedirectContext context)
	{
		if (context.Properties.GetParameter<string>(KeycloakAction) is { } action)
		{
			context.ProtocolMessage.SetParameter(KeycloakAction, action);
		}

		if (context.Properties.IsPersistent) context.ProtocolMessage.Scope += $" {OfflineAccess}";

		return Task.CompletedTask;
	}

	// The user cancelled, or came back with an old login page. Offer the login again instead of an error page.
	public override Task RemoteFailure(RemoteFailureContext context)
	{
		var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<SessionLoginEvents>>();
		logger.LogWarning(context.Failure, "Login was not completed");

		context.Response.Redirect(SessionEndpoints.AppLocation(context.HttpContext, "/auth/login"));
		context.HandleResponse();
		return Task.CompletedTask;
	}
}
