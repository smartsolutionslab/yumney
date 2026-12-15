namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Consumer-flavored shape of a remove-shopping-item request.</summary>
/// <param name="Name">Ingredient name.</param>
/// <param name="Quantity">Optional quantity; null removes the entire entry.</param>
/// <param name="Unit">Optional unit (g, ml, etc.).</param>
/// <param name="Reason">Optional removal reason ("bought", "skipped", etc.).</param>
public sealed record RemoveShoppingItemRequest(string Name, decimal? Quantity, string? Unit, string? Reason);
