using SmartSolutionsLab.Yumney.Shared.Quantities;

namespace SmartSolutionsLab.Yumney.Shopping.Client;

/// <summary>Body for remove-item DELETE.</summary>
public sealed record RemoveShoppingItemBody(string Name, decimal? Quantity = null, string? Unit = null, string? Reason = null);
