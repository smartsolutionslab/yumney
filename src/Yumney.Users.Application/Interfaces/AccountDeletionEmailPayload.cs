using SmartSolutionsLab.Yumney.Users.Domain.AppUserProfile;

namespace SmartSolutionsLab.Yumney.Users.Application.Interfaces;

/// <summary>
/// Snapshot of the data needed to render the deletion-confirmation email,
/// captured from the user's profile + Keycloak account before the GDPR purge
/// runs.
/// </summary>
public sealed record AccountDeletionEmailPayload(
	Email RecipientEmail,
	DisplayName DisplayName,
	PreferredLanguage Language);
