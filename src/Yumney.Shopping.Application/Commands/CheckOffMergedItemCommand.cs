using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Commands;

/// <summary>
/// Tick (or untick) an item on the merged shopping list: ticking buys whatever is still open
/// of it, unticking takes back everything bought of it.
/// </summary>
public sealed record CheckOffMergedItemCommand(ItemName ItemName, Unit? Unit, bool IsChecked) : ICommand<Result>;
