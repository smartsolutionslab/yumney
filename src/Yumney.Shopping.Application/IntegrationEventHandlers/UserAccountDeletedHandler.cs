using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Contracts;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.IntegrationEventHandlers;

/// <summary>
/// GDPR Art. 17 reaction (US-101). Wipes every shopping list (events + metadata
/// + read models) and every ledger / balance row owned by the deleted user.
/// </summary>
/// <param name="purger">Deletes the module's data for the deleted account.</param>
public sealed class UserAccountDeletedHandler(IShoppingUserDataPurger purger)
	: IIntegrationEventHandler<UserAccountDeletedIntegrationEvent>
{
	public Task HandleAsync(UserAccountDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
		purger.PurgeAsync(OwnerIdentifier.From(integrationEvent.KeycloakUserId), cancellationToken);
}
