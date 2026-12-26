namespace SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;

/// <summary>What one ledger event did to an item.</summary>
public sealed record ItemChange(ShoppingItemState Before, ShoppingItemState After);
