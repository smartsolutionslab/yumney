namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Consumer-flavored shape of a confirm-meal request.</summary>
/// <param name="Year">ISO year.</param>
/// <param name="WeekNumber">ISO week number 1-53.</param>
/// <param name="Day">English weekday name (Monday..Sunday).</param>
/// <param name="MealType">One of "Breakfast", "Lunch", "Dinner", "Snack".</param>
/// <param name="State">One of "Planned", "Cooked", "Skipped".</param>
public sealed record ConfirmMealRequest(int Year, int WeekNumber, string Day, string MealType, string State);
