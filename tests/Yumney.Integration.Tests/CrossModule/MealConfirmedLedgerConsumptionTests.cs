using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.Shared.Persistence.EventStore;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.CrossModule;

/// <summary>
/// Locks in the cross-module side effect of confirming a meal as cooked:
/// MealPlan publishes a <c>MealConfirmedIntegrationEvent</c> over Wolverine,
/// Shopping's <c>MealConfirmedHandler</c> consumes it and decrements the
/// owner's ledger via <c>MarkConsumed</c>. This is fire-and-forget in the
/// happy-path test — a regression that drops the handler registration or
/// breaks the event payload would silently pass everywhere else.
///
/// The test exercises every layer end-to-end: HTTP confirm in mealplan-api,
/// real Wolverine/RabbitMQ delivery, MealConfirmedHandler in shopping-api,
/// and shopping event-store persistence.
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public class MealConfirmedLedgerConsumptionTests(AspireFixture fixture) : IAsyncLifetime
{
	private const int TestWeek = 44;
	private const DayOfWeek TestDay = DayOfWeek.Sunday;

	public Task InitializeAsync() => fixture.ResetTestUserAsync();

	public Task DisposeAsync() => fixture.ResetTestUserAsync();

	[Fact]
	public async Task ConfirmMealAsCooked_WithExistingLedger_EmitsConsumedEventsForEachIngredient()
	{
		using var recipesClient = await fixture.CreateAuthenticatedClientAsync("recipes-api");
		using var mealplanClient = await fixture.CreateAuthenticatedClientAsync("mealplan-api");
		using var shoppingClient = await fixture.CreateAuthenticatedClientAsync("shopping-api");
		var mealPlan = new MealPlanDriver(mealplanClient, TestWeek);

		var recipeTitle = $"LedgerTest-{Guid.NewGuid():N}";

		// 1. Save a recipe with quantified ingredients.
		var recipeId = await recipesClient.SaveRecipeAsync(
			recipeTitle,
			servings: 4,
			("Pasta", 400m, "g"),
			("Tomato Sauce", 250m, "ml"),
			("Parmesan", 50m, "g"));

		// 2. Assign it to a meal slot.
		await mealPlan.AssignDinnerAsync(TestDay, recipeId, recipeTitle, servings: 4);

		// 3. Wait for the planned-recipes projection so MealPlan's read model
		//    knows about the assignment before we confirm.
		await mealPlan.WaitForPlannedRecipesAsync(recipeTitle);

		// 4. Pre-populate the ledger. MealConfirmedHandler short-circuits if
		//    no ledger exists for the owner — without this seed step a
		//    successful no-op would masquerade as a passing test.
		await AddManualItemAsync(shoppingClient, "Pasta", 400m, "g");
		await AddManualItemAsync(shoppingClient, "Tomato Sauce", 250m, "ml");
		await AddManualItemAsync(shoppingClient, "Parmesan", 50m, "g");

		// 5. Confirm the meal cooked. This is where the cross-module event fires.
		await mealPlan.ConfirmDinnerCookedAsync(TestDay);

		// 6. Wolverine delivers MealConfirmedIntegrationEvent → MealConfirmedHandler
		//    appends Consumed events to the ledger event stream. Poll until they
		//    land — there is no synchronous handle on this hop.
		var userId = await fixture.GetTestUserIdAsync();
		await Eventually.AssertAsync(
			async () =>
			{
				await using var ctx = await fixture.CreateShoppingDbContextAsync();
				var ledgerAggregateIds = await ctx.Set<AggregateMetadata>()
					.Where(metadata => metadata.OwnerId == userId)
					.Select(metadata => metadata.AggregateId)
					.ToListAsync();

				ledgerAggregateIds.Should().NotBeEmpty(
					"the AddManualItem calls in step 4 should have created a ledger aggregate");

				var consumedEvents = await ctx.Set<StoredEvent>()
					.Where(stored => ledgerAggregateIds.Contains(stored.AggregateId)
						&& stored.EventType == nameof(ShoppingItemConsumed))
					.ToListAsync();

				consumedEvents.Should().HaveCountGreaterThanOrEqualTo(
					3,
					"each of the three recipe ingredients should produce one Consumed event");
			},
			timeout: TimeSpan.FromSeconds(20));

		// 7. The IngredientBalance read model should reflect the consumption
		//    across the same projection pipeline. ConsumedTotal is
		//    incremented by ShoppingItemConsumedModuleEvent.
		await Eventually.AssertAsync(
			async () =>
			{
				await using var ctx = await fixture.CreateShoppingReadDbContextAsync();
				var pasta = await ctx.IngredientBalanceReadItems
					.SingleOrDefaultAsync(r => r.OwnerId == userId && r.ItemName == "Pasta");
				pasta.Should().NotBeNull();
				pasta!.ConsumedTotal.Should().Be(400m);
			},
			timeout: TimeSpan.FromSeconds(20));
	}

	private static async Task AddManualItemAsync(HttpClient shoppingClient, string name, decimal quantity, string unit)
	{
		var response = await shoppingClient.PostAsJsonAsync(
			"/api/v1/shopping-lists/items",
			new { name, quantity, unit });
		response.IsSuccessStatusCode.Should().BeTrue(
			$"AddManualItem must succeed to seed the ledger; got {response.StatusCode}");
	}
}
