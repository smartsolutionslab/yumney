using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.Shopping.Application.IntegrationEventHandlers;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.CrossModule;

/// <summary>
/// Locks in that Shopping's <c>EfCoreInboxStore</c> is actually consulted by
/// the Wolverine consumer pipeline — not just registered in DI. The generic
/// <c>IntegrationEventConsumer&lt;T&gt;</c> calls
/// <c>IInboxStore.TryProcessAsync</c>, which on success commits a row keyed
/// by (messageId, fully-qualified handler type name) in the
/// <c>InboxMessages</c> table together with the handler's writes.
///
/// Without this test, a misconfigured DI graph (e.g. `TryAddScoped` losing
/// to a later `NoOpInboxStore` registration, or the consumer skipping the
/// inbox call entirely) would not be detectable from outside — handlers
/// would still run, but redelivery dedup would be silently broken.
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public class InboxPipelineInvocationTests(AspireFixture fixture) : IAsyncLifetime
{
	private const int TestWeek = 41;
	private const DayOfWeek TestDay = DayOfWeek.Wednesday;

	public Task InitializeAsync() => fixture.ResetTestUserAsync();

	public Task DisposeAsync() => fixture.ResetTestUserAsync();

	[Fact]
	public async Task ConfirmMealAsCooked_FlowsThroughInboxStore_BeforeHandlerInvocation()
	{
		using var recipesClient = await fixture.CreateAuthenticatedClientAsync("recipes-api");
		using var mealplanClient = await fixture.CreateAuthenticatedClientAsync("mealplan-api");
		var mealPlan = new MealPlanDriver(mealplanClient, TestWeek);

		var recipeTitle = $"InboxTest-{Guid.NewGuid():N}";
		var recipeId = await recipesClient.SaveRecipeAsync(recipeTitle, servings: 2);
		await mealPlan.AssignDinnerAsync(TestDay, recipeId, recipeTitle, servings: 2);
		await mealPlan.WaitForPlannedRecipesAsync(recipeTitle);

		// Capture the timestamp boundary before triggering the cross-module event,
		// so the assertion can ignore inbox rows produced by earlier tests in
		// the same Aspire collection.
		var startedAt = DateTime.UtcNow.AddSeconds(-1); // 1s slack for clock drift

		await mealPlan.ConfirmDinnerCookedAsync(TestDay);

		// Wolverine routes MealConfirmedIntegrationEvent → IntegrationEventConsumer<T>
		// → IInboxStore.TryProcessAsync(messageId, "...MealConfirmedHandler", handler)
		// → MealConfirmedHandler. Poll the inbox table until the dedup row lands.
		var expectedConsumer = typeof(MealConfirmedHandler).FullName!;

		await Eventually.AssertAsync(
			async () =>
			{
				await using var ctx = await fixture.CreateShoppingDbContextAsync();
				var matchingRow = await ctx.InboxMessages
					.Where(message => message.ConsumerName == expectedConsumer && message.ProcessedAt >= startedAt)
					.OrderByDescending(message => message.ProcessedAt)
					.FirstOrDefaultAsync();

				matchingRow.Should().NotBeNull(
					$"the consumer pipeline must record an inbox row for {expectedConsumer} after the event is dispatched");
				matchingRow!.MessageId.Should().NotBe(Guid.Empty);
			},
			timeout: TimeSpan.FromSeconds(20));
	}
}
