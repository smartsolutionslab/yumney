namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Trimmed merged-list shape returned to chat tools.</summary>
public sealed record ShoppingListLookupResult(IReadOnlyList<ShoppingListLookupItem> Items);
