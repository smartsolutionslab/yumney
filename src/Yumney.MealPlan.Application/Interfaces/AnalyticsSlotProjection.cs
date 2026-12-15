using SmartSolutionsLab.Yumney.MealPlan.Application.DTOs;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.Shared.Paging;

namespace SmartSolutionsLab.Yumney.MealPlan.Application.Interfaces;

public sealed record AnalyticsSlotProjection(
	Guid? RecipeIdentifier,
	string? RecipeTitle,
	string State,
	DateOnly Date);
