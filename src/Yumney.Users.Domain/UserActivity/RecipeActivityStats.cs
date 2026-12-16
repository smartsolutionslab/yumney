namespace SmartSolutionsLab.Yumney.Users.Domain.UserActivity;

public sealed record RecipeActivityStats(int CookCount, DateTime? LastCookedAt, int ViewCount);
