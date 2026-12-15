using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shopping.Application.Common;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Commands.Handlers;

public sealed class CheckOffItemCommandHandler(
	IShoppingListEventStore eventStore,
	IPurchaseRecorder purchaseRecorder,
	ICurrentUser currentUser)
	: ICommandHandler<CheckOffItemCommand, Result>
{
	public async Task<Result> HandleAsync(CheckOffItemCommand command, CancellationToken cancellationToken = default)
	{
		var (listIdentifier, itemId, isChecked) = command;

		var shoppingList = await eventStore.LoadAsync(listIdentifier, cancellationToken);

		var owner = currentUser.AsOwner();

		if (shoppingList.Owner != owner) return Result.Failure(CheckOffItemErrors.AccessDenied);

		var purchases = shoppingList.Items.Where(item => item.Id == itemId).PurchasesChangedBy(isChecked);

		if (isChecked)
		{
			shoppingList.CheckOffItem(itemId);
		}
		else
		{
			shoppingList.UncheckItem(itemId);
		}

		await eventStore.SaveAsync(shoppingList, cancellationToken);
		await purchaseRecorder.RecordAsync(owner, purchases, isChecked, cancellationToken);

		return Result.Success();
	}
}
