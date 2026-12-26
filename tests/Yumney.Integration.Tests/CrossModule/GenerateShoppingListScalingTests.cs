using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.CrossModule;

/// <summary>
/// Locks in the scaling and merging math in
/// <c>GenerateShoppingListCommandHandler</c>. Two recipes share an
/// ingredient (Pasta, in grams) but are planned with serving counts that do
/// not equal their recipe-default servings — so each recipe contributes a
/// different *scaled* quantity, and the merge step must sum them. A bug in
/// the scale factor, the merge key, or the rounding strategy would all be
/// caught here while the existing flow tests assert only "items > 0".
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public class GenerateShoppingListScalingTests(AspireFixture fixture) : IAsyncLifetime
{
	private const int TestWeek = 43;

	public Task InitializeAsync() => fixture.ResetTestUserAsync();

	public Task DisposeAsync() => fixture.ResetTestUserAsync();

	[Fact]
	public async Task GenerateShoppingList_TwoRecipesShareIngredient_MergesScaledQuantities()
	{
		using var recipesClient = await fixture.CreateAuthenticatedClientAsync("recipes-api");
		using var mealplanClient = await fixture.CreateAuthenticatedClientAsync("mealplan-api");
		using var shoppingClient = await fixture.CreateAuthenticatedClientAsync("shopping-api");
		var mealPlan = new MealPlanDriver(mealplanClient, TestWeek);

		// Recipe A: Pasta 200g, default 4 servings — planned for 6 servings → scale 1.5 → 300g.
		var recipeATitle = $"ScaleA-{Guid.NewGuid():N}";
		var recipeAId = await recipesClient.SaveRecipeAsync(recipeATitle, servings: 4, ("Pasta", 200m, "g"));

		// Recipe B: Pasta 100g + Tomato Sauce 200ml, default 2 servings —
		// planned for 3 servings → scale 1.5 → 150g pasta + 300ml sauce.
		// Tomato Sauce avoids the default staples list (salt/pepper/olive oil/
		// vegetable oil/flour/sugar/butter/eggs/garlic/onion) — those are
		// stripped out of the generated shopping list and would mask the
		// merge assertion below.
		var recipeBTitle = $"ScaleB-{Guid.NewGuid():N}";
		var recipeBId = await recipesClient.SaveRecipeAsync(recipeBTitle, servings: 2, ("Pasta", 100m, "g"), ("Tomato Sauce", 200m, "ml"));

		// Assign both to the same week with the chosen serving counts.
		await mealPlan.AssignDinnerAsync(DayOfWeek.Monday, recipeAId, recipeATitle, servings: 6);
		await mealPlan.AssignDinnerAsync(DayOfWeek.Tuesday, recipeBId, recipeBTitle, servings: 3);

		// Wait for both planned recipes to land in the read model.
		await mealPlan.WaitForPlannedRecipesAsync(recipeATitle, recipeBTitle);

		// Generate. The handler scales each recipe's ingredients to the planned
		// servings, then merges by case-insensitive name + unit key.
		var generated = await mealPlan.GenerateShoppingListAsync();

		// Two distinct items hit the shopping list: merged Pasta and Tomato Sauce.
		// (If the merge key broke, this would be 3.)
		generated.GetProperty("itemsAdded").GetInt32().Should().Be(2);

		// Verify the merged read model carries the *summed* scaled totals,
		// not the unscaled ones from either recipe alone.
		await Eventually.AssertAsync(
			async () =>
			{
				var response = await shoppingClient.GetAsync("/api/v1/shopping-lists/merged");
				response.StatusCode.Should().Be(HttpStatusCode.OK);
				var merged = await response.Content.ReadFromJsonAsync<JsonElement>(AspireFixture.JsonOptions);
				var items = merged.GetProperty("items").EnumerateArray().ToList();

				var pasta = items.SingleOrDefault(entry =>
					string.Equals(entry.GetProperty("itemName").GetString(), "Pasta", StringComparison.OrdinalIgnoreCase) &&
					entry.GetProperty("unit").GetString() == "g");
				pasta.ValueKind.Should().NotBe(JsonValueKind.Undefined, "Pasta should be present once after the merge");
				pasta.GetProperty("totalQuantity").GetDecimal().Should().Be(450m, "200g × 1.5 + 100g × 1.5 = 450g");

				var sauce = items.SingleOrDefault(entry =>
					string.Equals(entry.GetProperty("itemName").GetString(), "Tomato Sauce", StringComparison.OrdinalIgnoreCase));
				sauce.ValueKind.Should().NotBe(JsonValueKind.Undefined);
				sauce.GetProperty("totalQuantity").GetDecimal().Should().Be(300m, "200ml × 1.5 = 300ml");
			},
			timeout: TimeSpan.FromSeconds(15));
	}
}
