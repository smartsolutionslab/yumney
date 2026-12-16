namespace SmartSolutionsLab.Yumney.MealPlan.Application.Interfaces;

public interface IRecipeCatalogProvider
{
	Task<IReadOnlyList<RecipeCatalogEntry>> ListAsync(int pageSize, CancellationToken cancellationToken = default);
}
