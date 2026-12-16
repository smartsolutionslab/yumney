using SmartSolutionsLab.Yumney.Users.Domain.AppUserProfile;

namespace SmartSolutionsLab.Yumney.Users.Application.Interfaces;

/// <summary>
/// Sends the GDPR account-deletion confirmation email. The message is
/// localised by the user's <see cref="PreferredLanguage" /> captured before
/// purge — by send-time the profile row is already gone.
/// </summary>
public interface IAccountDeletionEmailSender
{
	Task SendAsync(AccountDeletionEmailPayload payload, CancellationToken cancellationToken = default);
}
