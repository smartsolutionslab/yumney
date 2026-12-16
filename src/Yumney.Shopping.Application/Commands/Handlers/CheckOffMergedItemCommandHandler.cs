using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Commands.Handlers;

public sealed class CheckOffMergedItemCommandHandler(IShoppingEventStore eventStore, ICurrentUser currentUser)
	: ICommandHandler<CheckOffMergedItemCommand, Result>
{
	public async Task<Result> HandleAsync(CheckOffMergedItemCommand command, CancellationToken cancellationToken = default)
	{
		var (itemName, unit, isChecked) = command;

		var ledger = await eventStore.FindAsync(currentUser.AsOwner(), cancellationToken);
		if (ledger is null) return Result.Success();

		if (isChecked)
		{
			ledger.MarkRemainingBought(itemName, unit);
		}
		else
		{
			ledger.RevertAllPurchases(itemName, unit);
		}

		await eventStore.SaveAsync(ledger, cancellationToken);

		return Result.Success();
	}
}
