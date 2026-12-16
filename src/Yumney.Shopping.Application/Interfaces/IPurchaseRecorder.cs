using SmartSolutionsLab.Yumney.Shopping.Application.Common;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;

/// <summary>
/// Books checked-off items into the owner's stock (or takes them back on
/// uncheck). Runs as its own unit of work: the shopping list has already
/// been saved and its outbox flushed by the time purchases are recorded.
/// </summary>
public interface IPurchaseRecorder
{
	Task RecordAsync(
		OwnerIdentifier owner,
		IReadOnlyList<Purchase> purchases,
		bool isChecked,
		CancellationToken cancellationToken = default);
}
