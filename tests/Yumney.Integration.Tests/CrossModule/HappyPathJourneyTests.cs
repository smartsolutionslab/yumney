using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.CrossModule;

/// <summary>
/// Single end-to-end happy-path journey that exercises every major piece of the
/// backend stack working together: Keycloak (real OIDC token), all four APIs
/// behind JWT auth, the four PostgreSQL databases (recipesdb, mealplandb,
/// shoppingdb, usersdb), RabbitMQ-driven projections, and cross-service HTTP
/// calls with JWT forwarding (mealplan → recipes/users/shopping via
/// AuthTokenDelegatingHandler).
///
/// The test deliberately writes through public HTTP endpoints only, then reads
/// back both via HTTP and directly from the database to confirm projections
/// caught up. A failure in any of these layers fails the test.
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public class HappyPathJourneyTests(AspireFixture fixture) : IAsyncLifetime
{
	private const int JourneyWeek = 47;
	private const DayOfWeek JourneyDay = DayOfWeek.Saturday;

	public Task InitializeAsync() => fixture.ResetTestUserAsync();

	public Task DisposeAsync() => fixture.ResetTestUserAsync();

	[Fact]
	public async Task UserJourney_FromRecipeImportToCookedHistory_PassesThroughEntireBackend()
	{
		using var recipesClient = await fixture.CreateAuthenticatedClientAsync("recipes-api");
		using var mealplanClient = await fixture.CreateAuthenticatedClientAsync("mealplan-api");
		using var shoppingClient = await fixture.CreateAuthenticatedClientAsync("shopping-api");
		var mealPlan = new MealPlanDriver(mealplanClient, JourneyWeek);

		var recipeTitle = $"Journey-{Guid.NewGuid():N}";

		// 1. Save recipe (recipes-api → recipesdb).
		var recipeIdentifier = await recipesClient.SaveRecipeAsync(
			recipeTitle,
			servings: 4,
			("Pasta", 400m, "g"),
			("Tomato Sauce", 250m, "ml"),
			("Parmesan", 50m, "g"));
		await AssertRecipeIsPersistedAsync(recipeIdentifier, recipeTitle);

		// 2. Assign recipe to a meal slot (mealplan-api → mealplandb event store).
		await mealPlan.AssignDinnerAsync(JourneyDay, recipeIdentifier, recipeTitle, servings: 4);

		// 3. Wait for the planned-recipes projection driven via Wolverine/RabbitMQ.
		await mealPlan.WaitForPlannedRecipesAsync(recipeTitle);

		// 4. Generate shopping list — exercises mealplan → recipes/users/shopping
		// over HTTP with JWT forwarding, plus a write to the shopping event store.
		var generated = await mealPlan.GenerateShoppingListAsync();
		generated.GetProperty("itemsAdded").GetInt32().Should().BeGreaterThan(0);

		// 5. Wait for the merged shopping list projection (RabbitMQ → shoppingdb read model).
		await AssertMergedListContainsIngredientsAsync(shoppingClient);

		// 6. Mark the meal as cooked — emits MealMarkedAsCookedModuleEvent and
		// re-fetches ingredients from recipes-api (still JWT-forwarded).
		await mealPlan.ConfirmDinnerCookedAsync(JourneyDay);

		// 7. The cooked meal is now searchable in history (mealplan read model).
		await mealPlan.WaitForHistoryAsync(recipeTitle);
	}

	private static async Task AssertMergedListContainsIngredientsAsync(HttpClient shoppingClient)
	{
		await Eventually.AssertAsync(
			async () =>
			{
				var response = await shoppingClient.GetAsync("/api/v1/shopping-lists/merged");
				response.StatusCode.Should().Be(HttpStatusCode.OK);
				var merged = await response.Content.ReadFromJsonAsync<JsonElement>(AspireFixture.JsonOptions);
				var names = merged.GetProperty("items").EnumerateArray()
					.Select(entry => entry.GetProperty("itemName").GetString())
					.ToList();
				names.Should().Contain("Pasta");
				names.Should().Contain("Tomato Sauce");
				names.Should().Contain("Parmesan");
			},
			timeout: TimeSpan.FromSeconds(15));
	}

	private async Task AssertRecipeIsPersistedAsync(Guid recipeIdentifier, string expectedTitle)
	{
		await using var ctx = await fixture.CreateRecipesDbContextAsync();
		var recipeId = global::SmartSolutionsLab.Yumney.Recipes.Domain.Recipe.RecipeIdentifier.From(recipeIdentifier);
		var recipe = await ctx.Recipes.SingleAsync(r => r.Id == recipeId);
		recipe.Title.Value.Should().Be(expectedTitle);
	}
}
