using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;

namespace SmartSolutionsLab.Yumney.Recipes.Infrastructure.Persistence;

/// <summary>
/// EF-backed implementation of <see cref="IRecipesUserDataPurger"/>. Bulk-deletes
/// every Recipe and RecipeFavorite scoped to the given Keycloak user id.
/// </summary>
/// <param name="context">Recipes database the user's data is deleted from.</param>
public sealed class RecipesUserDataPurger(RecipesDbContext context) : IRecipesUserDataPurger
{
	public async Task PurgeAsync(OwnerIdentifier owner, CancellationToken cancellationToken = default)
	{
		await context.RecipeFavorites
			.Where(favorite => favorite.Owner == owner)
			.ExecuteDeleteAsync(cancellationToken);

		await context.Recipes
			.Where(recipe => recipe.Owner == owner)
			.ExecuteDeleteAsync(cancellationToken);
	}
}
