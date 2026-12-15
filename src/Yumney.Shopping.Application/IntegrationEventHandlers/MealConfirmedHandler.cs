using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Contracts;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.IntegrationEventHandlers;

/// <summary>
/// Cross-module reaction to <see cref="MealConfirmedIntegrationEvent"/>.
/// For each ingredient carried in the event, marks the corresponding quantity
/// as consumed on the owner's shopping ledger. Items that are not on the
/// ledger are tolerated (the ledger clamps negative values).
/// </summary>
/// <param name="eventStore">Event store of the shopping ledgers.</param>
public sealed class MealConfirmedHandler(IShoppingEventStore eventStore)
	: IIntegrationEventHandler<MealConfirmedIntegrationEvent>
{
	/// <inheritdoc />
	public async Task HandleAsync(MealConfirmedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
	{
		if (integrationEvent.Ingredients.Count == 0) return;

		var owner = OwnerIdentifier.From(integrationEvent.OwnerId);
		var ledger = await eventStore.FindAsync(owner, cancellationToken);
		if (ledger is null) return;

		var source = ItemSource.From("meal-plan");
		foreach (var (name, quantity, unit) in integrationEvent.Ingredients)
		{
			var consumed = Quantity.Of(Amount.From(quantity), Unit.FromNullable(unit));
			ledger.MarkConsumed(ItemName.From(name), consumed, source);
		}

		await eventStore.SaveAsync(ledger, cancellationToken);
	}
}
