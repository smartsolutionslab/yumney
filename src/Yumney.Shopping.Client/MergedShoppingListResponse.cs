using SmartSolutionsLab.Yumney.Shared.Quantities;

namespace SmartSolutionsLab.Yumney.Shopping.Client;

/// <summary>Trimmed merged-list shape returned over the wire.</summary>
public sealed record MergedShoppingListResponse(IReadOnlyList<MergedShoppingListItemResponse> Items);
