using SmartSolutionsLab.Yumney.Shared.Quantities;

namespace SmartSolutionsLab.Yumney.Shopping.Client;

public sealed record ShoppingBalanceResponse(IReadOnlyList<ShoppingBalanceItem> Items);
