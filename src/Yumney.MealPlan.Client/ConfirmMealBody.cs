namespace SmartSolutionsLab.Yumney.MealPlan.Client;

/// <summary>Body for the confirm-meal PUT.</summary>
public sealed record ConfirmMealBody(string Day, string MealType, string State);
