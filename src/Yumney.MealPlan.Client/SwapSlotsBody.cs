namespace SmartSolutionsLab.Yumney.MealPlan.Client;

/// <summary>Body for the swap-slots PUT.</summary>
public sealed record SwapSlotsBody(string SourceDay, string TargetDay, string MealType);
