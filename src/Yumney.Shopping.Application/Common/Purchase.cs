using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Common;

/// <summary>One shopping-list item as bought: what and how much.</summary>
public sealed record Purchase(ItemName Name, Quantity Quantity);
