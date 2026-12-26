using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.CrossModule;

/// <summary>
/// MealPlan history (US-331) is built from denormalized slot read items —
/// the recipe title is captured at assignment time, so deleting the source
/// recipe afterwards must not erase the cooked-meal record.
///
/// MealPlan does not subscribe to <c>RecipeDeletedIntegrationEvent</c>; this
/// test pins that contract so a future "convenience" subscriber that
/// nulls out RecipeTitle on slot rows would fail the assertion instead of
/// silently shredding history.
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public class HistorySurvivesRecipeDeletionTests(AspireFixture fixture) : IAsyncLifetime
{
	private const int TestWeek = 42;
	private const DayOfWeek TestDay = DayOfWeek.Thursday;

	public Task InitializeAsync() => fixture.ResetTestUserAsync();

	public Task DisposeAsync() => fixture.ResetTestUserAsync();

	[Fact]
	public async Task DeleteRecipe_AfterMealCooked_LeavesHistoryEntryIntact()
	{
		using var recipesClient = await fixture.CreateAuthenticatedClientAsync("recipes-api");
		using var mealplanClient = await fixture.CreateAuthenticatedClientAsync("mealplan-api");
		using var shoppingClient = await fixture.CreateAuthenticatedClientAsync("shopping-api");
		var mealPlan = new MealPlanDriver(mealplanClient, TestWeek);

		var recipeTitle = $"HistoryTest-{Guid.NewGuid():N}";

		// 1. Save → assign → cook the meal so a history row is materialized.
		var recipeId = await recipesClient.SaveRecipeAsync(recipeTitle, servings: 2);
		await mealPlan.AssignDinnerAsync(TestDay, recipeId, recipeTitle, servings: 2);
		await mealPlan.WaitForPlannedRecipesAsync(recipeTitle);
		await mealPlan.ConfirmDinnerCookedAsync(TestDay);

		// 2. Wait until the cooked entry is searchable in history (projection lag).
		await mealPlan.WaitForHistoryAsync(recipeTitle);

		// 3. Link a shopping list to the recipe. Shopping reacts to the deletion, which
		//    shows below that RecipeDeletedIntegrationEvent went over the bus.
		var listId = await shoppingClient.CreateShoppingListAsync(recipeId);
		await fixture.WaitForRecipeReferenceAsync(listId, recipeId);

		// 4. Delete the source recipe and wait for Shopping's reaction.
		await recipesClient.DeleteRecipeAsync(recipeId);
		await fixture.WaitForRecipeReferenceAsync(listId, recipeIdentifier: null);

		// 5. The history entry must survive. A subscriber in MealPlan would run in its own
		//    process, so keep checking for a moment after Shopping is done.
		await Eventually.RemainsAsync(() => mealPlan.AssertHistoryContainsAsync(recipeTitle), TimeSpan.FromSeconds(2));
	}
}
