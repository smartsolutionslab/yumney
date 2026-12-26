using Aspire.Hosting.Testing;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;
using SmartSolutionsLab.Yumney.Recipes.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;
using SmartSolutionsLab.Yumney.TestBuilders.Recipes;
using Xunit;
using MealPlanOwner = SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan.OwnerIdentifier;
using MealPlanScopes = SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel.ProjectionScopes;
using RecipeOwner = SmartSolutionsLab.Yumney.Recipes.Domain.Recipe.OwnerIdentifier;
using ShoppingScopes = SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel.ProjectionScopes;

namespace SmartSolutionsLab.Yumney.Integration.Tests.CrossModule;

/// <summary>
/// Each module's UserAccountDataPurger is the consumer the Wolverine
/// outbox calls when <c>UserAccountDeletedIntegrationEvent</c> fires. A
/// transient consumer error triggers Wolverine to redeliver the same event,
/// so the purger MUST be safe to call twice with the same owner — first
/// call drains the rows, second call must short-circuit (or no-op) without
/// throwing. These tests pin that invariant directly at the purger seam
/// rather than trying to fake Wolverine redelivery end-to-end.
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public class UserAccountDeletionIdempotencyTests(AspireFixture fixture)
{
	[Fact]
	public async Task RecipesUserDataPurger_CalledTwiceForSameOwner_DoesNotThrowAndLeavesNoRows()
	{
		var owner = RecipeOwner.From($"idempotency-recipes-{Guid.NewGuid():N}");
		var recipe = RecipeBuilder.A().OwnedBy(owner).Build();
		await fixture.SeedRecipesAsync(recipe);

		await PurgeRecipesAsync(owner);
		var act = () => PurgeRecipesAsync(owner);

		await act.Should().NotThrowAsync();
		await using var ctx = await fixture.CreateRecipesDbContextAsync();
		var remaining = await ctx.Recipes.CountAsync(r => r.Owner == owner);
		remaining.Should().Be(0);
	}

	[Fact]
	public async Task ShoppingUserDataPurger_CalledTwiceForSameOwner_DoesNotThrow()
	{
		var owner = OwnerIdentifier.From($"idempotency-shopping-{Guid.NewGuid():N}");

		// No seed needed — purger must survive an empty state too, which is the
		// most-common redelivery case (consumer already purged on first try).
		await PurgeShoppingAsync(owner);
		var act = () => PurgeShoppingAsync(owner);

		await act.Should().NotThrowAsync();
	}

	[Fact]
	public async Task MealPlanUserDataPurger_CalledTwiceForSameOwner_DoesNotThrow()
	{
		var owner = MealPlanOwner.From($"idempotency-mealplan-{Guid.NewGuid():N}");

		await PurgeMealPlanAsync(owner);
		var act = () => PurgeMealPlanAsync(owner);

		await act.Should().NotThrowAsync();
	}

	[Fact]
	public async Task ShoppingUserDataPurger_WhileAProjectionIsWriting_LeavesNoRows()
	{
		var owner = OwnerIdentifier.From($"purge-race-shopping-{Guid.NewGuid():N}");
		await using var projection = await fixture.CreateShoppingDbContextAsync();

		await PurgeDuringProjectionAsync(
			projection,
			ShoppingScopes.MergedList(owner.Value),
			new ShoppingLedgerReadItem { Id = Guid.NewGuid(), OwnerId = owner.Value, ItemName = "Milk", LastUpdated = DateTime.UtcNow },
			() => PurgeShoppingAsync(owner));

		(await projection.Set<ShoppingLedgerReadItem>().CountAsync(row => row.OwnerId == owner.Value)).Should().Be(0);
	}

	[Fact]
	public async Task MealPlanUserDataPurger_WhileAProjectionIsWriting_LeavesNoRows()
	{
		var owner = MealPlanOwner.From($"purge-race-mealplan-{Guid.NewGuid():N}");
		await using var projection = await CreateMealPlanDbContextAsync();

		await PurgeDuringProjectionAsync(
			projection,
			MealPlanScopes.MealPlan(owner.Value),
			new MealPlanWeekReadItem { OwnerId = owner.Value, Week = "2026-W01", LastUpdated = DateTime.UtcNow },
			() => PurgeMealPlanAsync(owner));

		(await projection.Set<MealPlanWeekReadItem>().CountAsync(row => row.OwnerId == owner.Value)).Should().Be(0);
	}

	// Plays a projection that holds its lock and saves its row only after the purge has started.
	private static async Task PurgeDuringProjectionAsync(DbContext projection, string scope, object row, Func<Task> purge)
	{
		var purging = Task.CompletedTask;
		await projection.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			await using var transaction = await projection.Database.BeginTransactionAsync();
			await projection.LockProjectionAsync(scope);

			purging = purge();
			await Task.Delay(TimeSpan.FromMilliseconds(500));
			purging.IsCompleted.Should().BeFalse("the purge must wait for the projection");

			projection.Add(row);
			await projection.SaveChangesAsync();
			await transaction.CommitAsync();
		});
		await purging;
	}

	private async Task PurgeRecipesAsync(RecipeOwner owner)
	{
		await using var ctx = await fixture.CreateRecipesDbContextAsync();
		var purger = new RecipesUserDataPurger(ctx);
		await purger.PurgeAsync(owner);
	}

	private async Task PurgeShoppingAsync(OwnerIdentifier owner)
	{
		// Through the inbox, as in the running host: it provides the transaction.
		await using var ctx = await fixture.CreateShoppingDbContextAsync();
		var purger = new ShoppingUserDataPurger(ctx);
		var inbox = new InboxStore<ShoppingDbContext>(ctx);
		await inbox.TryProcessAsync(Guid.NewGuid(), nameof(ShoppingUserDataPurger), ct => purger.PurgeAsync(owner, ct));
	}

	private async Task PurgeMealPlanAsync(MealPlanOwner owner)
	{
		await using var ctx = await CreateMealPlanDbContextAsync();
		var purger = new MealPlanUserDataPurger(ctx);
		await purger.PurgeAsync(owner);
	}

	private async Task<MealPlanDbContext> CreateMealPlanDbContextAsync()
	{
		var connectionString = await fixture.App.GetConnectionStringAsync("mealplandb");
		var optionsBuilder = new DbContextOptionsBuilder<MealPlanDbContext>();
		optionsBuilder.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure());
		return new MealPlanDbContext(optionsBuilder.Options);
	}
}
