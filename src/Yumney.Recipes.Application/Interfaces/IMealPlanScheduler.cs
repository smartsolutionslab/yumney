namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>
/// Consumer-defined contract for assigning recipes to slots in the user's
/// weekly meal plan. Owned by Recipes (the chat surface is the consumer)
/// per CLAUDE.md cross-module rule + ADR 0002.
/// </summary>
public interface IMealPlanScheduler
{
	/// <summary>Assign a recipe to a meal slot in the given week.</summary>
	/// <param name="request">Year, week, day, recipe, meal type, optional servings.</param>
	/// <param name="cancellationToken">Cancellation propagated to the call.</param>
	/// <returns>True if the assignment succeeded, false if the upstream rejected it.</returns>
	Task<bool> AssignAsync(AssignMealRequest request, CancellationToken cancellationToken = default);
}
