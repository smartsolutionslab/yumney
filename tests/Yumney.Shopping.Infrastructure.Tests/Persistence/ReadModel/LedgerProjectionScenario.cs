using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Persistence.EventStore;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger.Events;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Tests.Persistence.ReadModel;

/// <summary>A ledger whose events can be stored in one order and delivered in another.</summary>
/// <param name="context">Database holding the events and the read model.</param>
internal sealed class LedgerProjectionScenario(ShoppingDbContext context)
{
	public const string OwnerId = "user-1";

	private readonly Guid ledgerId = Guid.CreateVersion7();
	private readonly ShoppingLedgerProjectionHandler mergedList = new(context);
	private readonly IngredientBalanceProjectionHandler pantry = new(context, CatalogOnlyFoods());
	private int version;

	public async Task HappensAsync(IDomainEvent domainEvent)
	{
		await StoreAsync(domainEvent);
		await DeliverAsync(domainEvent);
	}

	public async Task StoreAsync(params IDomainEvent[] events)
	{
		if (version == 0) context.ShoppingAggregates.Add(new AggregateMetadata { AggregateId = ledgerId, OwnerId = OwnerId });

		foreach (var domainEvent in events)
		{
			context.ShoppingEvents.Add(new StoredEvent
			{
				Id = Guid.CreateVersion7(),
				AggregateId = ledgerId,
				EventType = domainEvent.GetType().Name,
				EventData = ShoppingLedgerEventSerializer.Instance.Serialize(domainEvent),
				Version = ++version,
				OccurredAt = domainEvent.OccurredOn,
			});
		}

		await context.SaveChangesAsync();
	}

	public async Task DeliverAsync(params IDomainEvent[] events)
	{
		foreach (var domainEvent in events)
		{
			await DeliverAsync(domainEvent);
		}
	}

	private static FoodResolver CatalogOnlyFoods()
	{
		var aliases = Substitute.For<IFoodAliasRepository>();
		aliases.FindManyAsync(Arg.Any<IReadOnlyCollection<ItemName>>(), Arg.Any<CancellationToken>())
			.Returns(new Dictionary<ItemName, ResolvedFood>());
		var interpreter = Substitute.For<IFoodInterpreter>();
		interpreter.InterpretAsync(Arg.Any<IReadOnlyCollection<ItemName>>(), Arg.Any<CancellationToken>())
			.Returns(new Dictionary<ItemName, ResolvedFood>());
		return new FoodResolver(aliases, interpreter);
	}

	private Task DeliverAsync(IDomainEvent domainEvent) => domainEvent switch
	{
		ShoppingItemAdded added => mergedList.HandleAsync(new ShoppingItemAddedModuleEvent(OwnerId, added)),
		ShoppingItemQuantityAdjusted adjusted => mergedList.HandleAsync(new ShoppingItemQuantityAdjustedModuleEvent(OwnerId, adjusted)),
		ShoppingItemBought bought => DeliverToBothAsync(new ShoppingItemBoughtModuleEvent(OwnerId, bought)),
		ShoppingItemUndoBought undone => DeliverToBothAsync(new ShoppingItemUndoBoughtModuleEvent(OwnerId, undone)),
		ShoppingItemRemoved removed => DeliverToBothAsync(new ShoppingItemRemovedModuleEvent(OwnerId, removed)),
		ShoppingItemConsumed consumed => pantry.HandleAsync(new ShoppingItemConsumedModuleEvent(OwnerId, consumed)),
		ShoppingItemAddedAsAtHome atHome => pantry.HandleAsync(new ShoppingItemAddedAsAtHomeModuleEvent(OwnerId, atHome)),
		ShoppingItemMarkedAsFrozen frozen => pantry.HandleAsync(new ShoppingItemMarkedAsFrozenModuleEvent(OwnerId, frozen)),
		_ => throw new ArgumentOutOfRangeException(nameof(domainEvent), domainEvent, "No projection listens to this event."),
	};

	private async Task DeliverToBothAsync(ShoppingItemBoughtModuleEvent moduleEvent)
	{
		await mergedList.HandleAsync(moduleEvent);
		await pantry.HandleAsync(moduleEvent);
	}

	private async Task DeliverToBothAsync(ShoppingItemUndoBoughtModuleEvent moduleEvent)
	{
		await mergedList.HandleAsync(moduleEvent);
		await pantry.HandleAsync(moduleEvent);
	}

	private async Task DeliverToBothAsync(ShoppingItemRemovedModuleEvent moduleEvent)
	{
		await mergedList.HandleAsync(moduleEvent);
		await pantry.HandleAsync(moduleEvent);
	}
}
