namespace SmartSolutionsLab.Yumney.Recipes.Client;

public interface IRecipesClient
{
	Task<RecipeResponse?> GetRecipeAsync(Guid recipeId, CancellationToken cancellationToken = default);

	Task<RecipeCatalogResponse> ListRecipeCatalogAsync(int pageSize, CancellationToken cancellationToken = default);
}
