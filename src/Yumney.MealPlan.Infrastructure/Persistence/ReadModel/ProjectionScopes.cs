namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;

/// <summary>Name of the projection lock, shared by the projection and whoever deletes its rows.</summary>
public static class ProjectionScopes
{
	public static string MealPlan(string ownerId) => $"meal-plan:{ownerId}";
}
