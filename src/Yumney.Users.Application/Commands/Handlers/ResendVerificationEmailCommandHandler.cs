using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Users.Application.Interfaces;
using SmartSolutionsLab.Yumney.Users.Domain.AppUserProfile;

namespace SmartSolutionsLab.Yumney.Users.Application.Commands.Handlers;

public sealed class ResendVerificationEmailCommandHandler(IKeycloakAdminService keycloakAdmin)
	: ICommandHandler<ResendVerificationEmailCommand, Result>
{
	public async Task<Result> HandleAsync(ResendVerificationEmailCommand command, CancellationToken cancellationToken = default)
	{
		var email = command.Email;

		var findResult = await keycloakAdmin.FindUserByEmailAsync(email, cancellationToken);

		if (findResult is not KeycloakUserId keycloakUserId)
		{
			var findError = findResult.AsError();
			if (findError == VerificationErrors.UserNotFound) return Result.Success();

			return findError;
		}

		return await keycloakAdmin.SendVerificationEmailAsync(keycloakUserId, cancellationToken);
	}
}
