using SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Contracts;

namespace SmartSolutionsLab.Yumney.Recipes.Application.IntegrationEventHandlers;

/// <summary>
/// GDPR Art. 17 reaction (US-101). Wipes every Recipe and RecipeFavorite owned
/// by the deleted user.
/// </summary>
/// <param name="purger">Deletes the module's data for the deleted account.</param>
public sealed class UserAccountDeletedHandler(IRecipesUserDataPurger purger)
	: IIntegrationEventHandler<UserAccountDeletedIntegrationEvent>
{
	public Task HandleAsync(UserAccountDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
		purger.PurgeAsync(OwnerIdentifier.From(integrationEvent.KeycloakUserId), cancellationToken);
}
