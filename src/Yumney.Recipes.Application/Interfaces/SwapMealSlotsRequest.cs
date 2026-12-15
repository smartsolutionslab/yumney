namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Consumer-flavored shape of a swap-meal-slots request.</summary>
/// <param name="Year">ISO year.</param>
/// <param name="WeekNumber">ISO week number 1-53.</param>
/// <param name="SourceDay">English weekday name to swap from.</param>
/// <param name="TargetDay">English weekday name to swap to.</param>
/// <param name="MealType">One of "Breakfast", "Lunch", "Dinner", "Snack".</param>
public sealed record SwapMealSlotsRequest(int Year, int WeekNumber, string SourceDay, string TargetDay, string MealType);
