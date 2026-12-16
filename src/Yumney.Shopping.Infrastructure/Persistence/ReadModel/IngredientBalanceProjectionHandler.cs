using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Async projection handler that maintains per-ingredient at-home balance rows
/// in <see cref="IngredientBalanceReadItem"/>. Subscribes to ledger integration
/// events that affect the Bought / Consumed / Removed totals.
///
/// Powers the <see cref="GetIngredientBalanceQuery"/> ("what's at home right now")
/// and is the data source for the "What Can I Cook?" feature (US-342).
///
/// Rows are keyed by food, not by the name as written: "Tomaten" bought and
/// "tomatoes" cooked land on the same row. The row keeps the first name it saw.
/// </summary>
/// <param name="context">Shopping database holding the pantry rows.</param>
/// <param name="foods">Resolves item names to language-independent foods.</param>
/// <param name="timeProvider">Clock for the purchase and update timestamps.</param>
public sealed class IngredientBalanceProjectionHandler(ShoppingDbContext context, IFoodResolver foods, TimeProvider timeProvider)
	: IModuleEventHandler<ShoppingItemBoughtModuleEvent>,
	  IModuleEventHandler<ShoppingItemConsumedModuleEvent>,
	  IModuleEventHandler<ShoppingItemRemovedModuleEvent>,
	  IModuleEventHandler<ShoppingItemUndoBoughtModuleEvent>,
	  IModuleEventHandler<ShoppingItemAddedAsAtHomeModuleEvent>,
	  IModuleEventHandler<ShoppingItemMarkedAsFrozenModuleEvent>
{
	public Task HandleAsync(ShoppingItemBoughtModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		var now = timeProvider.GetUtcNow().UtcDateTime;
		return UpsertAsync(
			moduleEvent.OwnerId,
			inner.ItemName,
			inner.Quantity.Unit?.Value,
			row =>
			{
				row.BoughtTotal += inner.Quantity.Amount;
				row.LastBoughtAt = now;
			},
			cancellationToken);
	}

	public Task HandleAsync(ShoppingItemConsumedModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		return UpsertAsync(
			moduleEvent.OwnerId,
			inner.ItemName,
			inner.Quantity.Unit?.Value,
			row => row.ConsumedTotal += inner.Quantity.Amount,
			cancellationToken);
	}

	public Task HandleAsync(ShoppingItemRemovedModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		return UpsertAsync(
			moduleEvent.OwnerId,
			inner.ItemName,
			inner.Quantity.Unit?.Value,
			row => row.RemovedTotal += inner.Quantity.Amount,
			cancellationToken);
	}

	public Task HandleAsync(ShoppingItemUndoBoughtModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		return UpsertAsync(
			moduleEvent.OwnerId,
			inner.ItemName,
			inner.Quantity.Unit?.Value,
			row => row.BoughtTotal = Math.Max(0, row.BoughtTotal - inner.Quantity.Amount),
			cancellationToken);
	}

	public Task HandleAsync(ShoppingItemAddedAsAtHomeModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		var inner = moduleEvent.Inner;
		var now = timeProvider.GetUtcNow().UtcDateTime;
		return UpsertAsync(
			moduleEvent.OwnerId,
			inner.ItemName,
			inner.Quantity.Unit?.Value,
			row =>
			{
				row.BoughtTotal += inner.Quantity.Amount;
				row.LastBoughtAt = now;
			},
			cancellationToken);
	}

	public async Task HandleAsync(ShoppingItemMarkedAsFrozenModuleEvent moduleEvent, CancellationToken cancellationToken = default)
	{
		// Pure update: don't create a row if the item isn't on the ledger —
		// freezing a non-existent item is a no-op rather than a phantom entry.
		var inner = moduleEvent.Inner;
		var nameKey = (await foods.ResolveAsync(inner.ItemName, cancellationToken)).Key.Value;
		var unit = inner.Unit?.Value;
		var now = timeProvider.GetUtcNow().UtcDateTime;
		await context.UpdateAsync<IngredientBalanceReadItem>(
			row => row.OwnerId == moduleEvent.OwnerId && row.NameKey == nameKey && row.Unit == unit,
			row =>
			{
				row.Category = IngredientCategory.Frozen.Value;
				row.LastBoughtAt = now;
				row.LastUpdated = now;
			},
			cancellationToken);
	}

	private async Task UpsertAsync(
		string ownerId,
		ItemName itemName,
		string? unit,
		Action<IngredientBalanceReadItem> mutate,
		CancellationToken cancellationToken)
	{
		var food = await foods.ResolveAsync(itemName, cancellationToken);
		var now = timeProvider.GetUtcNow().UtcDateTime;
		var fresh = new IngredientBalanceReadItem
		{
			Id = Guid.CreateVersion7(),
			OwnerId = ownerId,
			ItemName = itemName.Value,
			NameKey = food.Key.Value,
			Unit = unit,
			Category = (food.Category ?? IngredientCategoryResolver.Resolve(itemName.Value) ?? IngredientCategory.Other).Value,
			LastUpdated = now,
		};

		if (!context.Database.IsNpgsql())
		{
			await context.UpsertAsync(RowOf(fresh), () => fresh, row => Apply(row, mutate, now), cancellationToken);
			return;
		}

		var row = await LockRowAsync(fresh, cancellationToken);
		Apply(row, mutate, now);
		await context.SaveChangesAsync(cancellationToken);
	}

	// Two purchases of the same food can be projected at once, and the handler
	// runs inside the inbox transaction, where a failed insert would abort the
	// whole transaction. Creating the row with ON CONFLICT DO NOTHING never
	// fails, and FOR UPDATE makes concurrent updates of the row wait their turn
	// instead of overwriting each other's totals.
	private async Task<IngredientBalanceReadItem> LockRowAsync(IngredientBalanceReadItem fresh, CancellationToken cancellationToken)
	{
		var (id, ownerId, itemName, nameKey, unit, category, lastUpdated) =
			(fresh.Id, fresh.OwnerId, fresh.ItemName, fresh.NameKey, fresh.Unit, fresh.Category, fresh.LastUpdated);
		await context.Database.ExecuteSqlAsync(
			$"""
			INSERT INTO "IngredientBalanceReadItems"
				("Id", "OwnerId", "ItemName", "NameKey", "Unit", "Category", "BoughtTotal", "ConsumedTotal", "RemovedTotal", "LastUpdated")
			VALUES ({id}, {ownerId}, {itemName}, {nameKey}, {unit}, {category}, 0, 0, 0, {lastUpdated})
			ON CONFLICT ("OwnerId", "NameKey", "Unit") DO NOTHING
			""",
			cancellationToken);

		return await context.Set<IngredientBalanceReadItem>()
			.FromSql(
				$"""
				SELECT * FROM "IngredientBalanceReadItems"
				WHERE "OwnerId" = {ownerId} AND "NameKey" = {nameKey} AND "Unit" IS NOT DISTINCT FROM {unit}
				FOR UPDATE
				""")
			.SingleAsync(cancellationToken);
	}

#pragma warning disable SA1204
	private static Expression<Func<IngredientBalanceReadItem, bool>> RowOf(IngredientBalanceReadItem fresh)
	{
		var (ownerId, nameKey, unit) = (fresh.OwnerId, fresh.NameKey, fresh.Unit);
		return row => row.OwnerId == ownerId && row.NameKey == nameKey && row.Unit == unit;
	}

	private static void Apply(IngredientBalanceReadItem row, Action<IngredientBalanceReadItem> mutate, DateTime now)
	{
		mutate(row);
		row.LastUpdated = now;
	}
#pragma warning restore SA1204
}
