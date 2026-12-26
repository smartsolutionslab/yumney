using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.CrossModule;

/// <summary>
/// End-to-end: DELETE /api/v1/recipes/{id} publishes RecipeDeletedIntegrationEvent,
/// Shopping subscribes and nulls the RecipeReference on any of the owner's lists
/// that pointed at the deleted recipe.
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public class RecipeDeletedPropagationTests(AspireFixture fixture) : IAsyncLifetime
{
	public Task InitializeAsync() => fixture.ResetTestUserAsync();

	public Task DisposeAsync() => fixture.ResetTestUserAsync();

	[Fact]
	public async Task DeleteRecipe_WithLinkedShoppingList_NullsRecipeReference()
	{
		using var recipesClient = await fixture.CreateAuthenticatedClientAsync("recipes-api");
		using var shoppingClient = await fixture.CreateAuthenticatedClientAsync("shopping-api");

		var recipeId = await recipesClient.SaveRecipeAsync("Deleted recipe");
		var listId = await shoppingClient.CreateShoppingListAsync(recipeId);

		// Wait for the shopping projection to index the recipe reference before
		// deleting. RecipeDeletedHandler queries the projection to find lists,
		// so the projection MUST have the row indexed before the delete event
		// arrives or the handler will return zero matches and bail out.
		await fixture.WaitForRecipeReferenceAsync(listId, recipeId);

		await recipesClient.DeleteRecipeAsync(recipeId);

		await fixture.WaitForRecipeReferenceAsync(listId, recipeIdentifier: null);
	}

	[Fact]
	public async Task DeleteRecipe_WithUnrelatedShoppingList_LeavesReferenceIntact()
	{
		using var recipesClient = await fixture.CreateAuthenticatedClientAsync("recipes-api");
		using var shoppingClient = await fixture.CreateAuthenticatedClientAsync("shopping-api");

		var deletedRecipe = await recipesClient.SaveRecipeAsync("Deleted recipe");
		var otherRecipe = await recipesClient.SaveRecipeAsync("Other recipe");
		var linkedToDeleted = await shoppingClient.CreateShoppingListAsync(deletedRecipe);
		var linkedToOther = await shoppingClient.CreateShoppingListAsync(otherRecipe);
		await fixture.WaitForRecipeReferenceAsync(linkedToDeleted, deletedRecipe);
		await fixture.WaitForRecipeReferenceAsync(linkedToOther, otherRecipe);

		await recipesClient.DeleteRecipeAsync(deletedRecipe);

		// The handler saves all its lists in one transaction. Once the first list has its
		// event, the handler is done, and an event for the other list would be there too.
		await Eventually.UntilAsync(
			() => IsReferenceClearedAsync(linkedToDeleted),
			because: "Shopping should clear the reference to the deleted recipe");
		(await IsReferenceClearedAsync(linkedToOther)).Should().BeFalse();
	}

	private async Task<bool> IsReferenceClearedAsync(Guid listId)
	{
		await using var context = await fixture.CreateShoppingDbContextAsync();
		return await context.Set<ShoppingListStoredEvent>()
			.AnyAsync(stored => stored.AggregateId == listId && stored.EventType == nameof(RecipeReferenceCleared));
	}
}
