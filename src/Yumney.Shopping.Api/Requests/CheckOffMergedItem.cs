using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Api.Requests;

public sealed record CheckOffMergedItem(string Name, string? Unit, bool IsChecked)
{
	public (ItemName ItemName, Unit? Unit, bool IsChecked) ToValueObjects() =>
		(ItemName.From(Name), Shopping.Domain.ShoppingList.Unit.FromNullable(Unit), IsChecked);
}
