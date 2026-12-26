namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>Names of the projection locks, shared by the projections and whoever deletes their rows.</summary>
public static class ProjectionScopes
{
	public static string MergedList(string ownerId) => $"merged-list:{ownerId}";

	public static string Pantry(string ownerId) => $"pantry:{ownerId}";

	public static string ShoppingList(Guid listId) => $"shopping-list:{listId}";
}
