using SmartSolutionsLab.Yumney.Shared.Quantities;

namespace SmartSolutionsLab.Yumney.Shopping.Client;

public sealed record AddShoppingItemRequest(string Name, decimal Quantity, string? Unit, string Source);
