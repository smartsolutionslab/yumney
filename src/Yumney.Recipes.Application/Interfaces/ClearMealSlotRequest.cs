namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Consumer-flavored shape of a clear-meal-slot request.</summary>
/// <param name="Year">ISO year.</param>
/// <param name="WeekNumber">ISO week number 1-53.</param>
/// <param name="Day">English weekday name.</param>
/// <param name="MealType">One of "Breakfast", "Lunch", "Dinner", "Snack".</param>
public sealed record ClearMealSlotRequest(int Year, int WeekNumber, string Day, string MealType);
