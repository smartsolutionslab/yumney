namespace SmartSolutionsLab.Yumney.Users.Infrastructure.Services;

/// <summary>
/// No service account token could be obtained, so the admin request was never sent.
/// <see cref="KeycloakTokenProvider"/> has already logged the cause.
/// </summary>
public sealed class KeycloakTokenUnavailableException() : Exception("No Keycloak service account token available");
