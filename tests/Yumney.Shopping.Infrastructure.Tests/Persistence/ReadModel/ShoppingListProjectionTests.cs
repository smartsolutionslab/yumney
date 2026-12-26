using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore.Events;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Tests.Persistence.ReadModel;

public sealed class ShoppingListProjectionTests : IDisposable
{
	private static readonly OwnerIdentifier Owner = OwnerIdentifier.From("owner-1");

	private readonly ShoppingDbContext context =
		new(new DbContextOptionsBuilder<ShoppingDbContext>().UseInMemoryDatabase($"list-{Guid.NewGuid()}").Options);

	private readonly IShoppingListEventStore lists = Substitute.For<IShoppingListEventStore>();
	private readonly ShoppingListProjection projection;
	private readonly RecipeReference recipe = RecipeReference.From(Guid.CreateVersion7());
	private readonly ShoppingList list;

	public ShoppingListProjectionTests()
	{
		projection = new ShoppingListProjection(context, lists, TimeProvider.System);
		list = ShoppingList.Create(
			ShoppingListTitle.From("Weekly Groceries"),
			Owner,
			[
				ShoppingListItem.Create(ItemName.From("Flour"), Quantity.Of(Amount.From(500), Unit.Gram), IngredientCategory.Dairy),
				ShoppingListItem.Create(ItemName.From("Salt"), null),
			],
			recipe);
		lists.FindAsync(list.Identifier, Arg.Any<CancellationToken>()).Returns(list);
	}

	public void Dispose() => context.Dispose();

	[Fact]
	public async Task Handle_FirstEventOfAList_WritesSummaryAndItems()
	{
		await CheckedArrivesAsync();

		(await SummaryAsync()).Should().BeEquivalentTo(new
		{
			OwnerId = "owner-1",
			Title = "Weekly Groceries",
			RecipeIdentifier = (Guid?)recipe.Value,
			ItemCount = 2,
		});
		(await ItemAsync("Flour")).Should().BeEquivalentTo(new
		{
			ListId = list.Identifier.Value,
			OwnerId = "owner-1",
			QuantityAmount = (decimal?)500,
			QuantityUnit = "g",
			Category = IngredientCategory.Dairy.Value,
			IsChecked = false,
		});
		(await ItemAsync("Salt")).QuantityAmount.Should().BeNull();
	}

	[Fact]
	public async Task Handle_CheckArrivesAfterItsUncheck_ItemStaysOpen()
	{
		var flour = list.Items[0].Id;
		list.CheckOffItem(flour).UncheckItem(flour);

		await projection.HandleAsync(new ListItemUncheckedModuleEvent(Owner.Value, list.Identifier.Value, new ListItemUnchecked(flour)));
		await CheckedArrivesAsync();

		(await ItemAsync("Flour")).IsChecked.Should().BeFalse();
	}

	[Fact]
	public async Task Handle_CreationArrivesAfterTheRecipeWasCleared_DoesNotBringTheRecipeBack()
	{
		list.ClearRecipeReference();
		var (identifier, title) = (list.Identifier, list.Title);

		await projection.HandleAsync(new RecipeReferenceClearedModuleEvent(Owner.Value, identifier.Value, new RecipeReferenceCleared()));
		await projection.HandleAsync(new ShoppingListCreatedModuleEvent(
			Owner.Value,
			identifier.Value,
			new ShoppingListCreated(identifier, title, Owner, recipe, DateTime.UtcNow)));

		(await SummaryAsync()).RecipeIdentifier.Should().BeNull();
	}

	[Fact]
	public async Task Handle_SameEventTwice_CountsItemsOnce()
	{
		await CheckedArrivesAsync();
		await CheckedArrivesAsync();

		(await SummaryAsync()).ItemCount.Should().Be(2);
		(await context.Set<ShoppingListItemReadItem>().CountAsync()).Should().Be(2);
	}

	[Fact]
	public async Task Handle_ListWasDeleted_RemovesItsRows()
	{
		await CheckedArrivesAsync();
		lists.FindAsync(list.Identifier, Arg.Any<CancellationToken>()).Returns((ShoppingList?)null);

		await CheckedArrivesAsync();

		(await context.Set<ShoppingListSummaryReadItem>().AnyAsync()).Should().BeFalse();
		(await context.Set<ShoppingListItemReadItem>().AnyAsync()).Should().BeFalse();
	}

	private Task CheckedArrivesAsync() =>
		projection.HandleAsync(new ListItemCheckedModuleEvent(Owner.Value, list.Identifier.Value, new ListItemChecked(list.Items[0].Id)));

	private Task<ShoppingListSummaryReadItem> SummaryAsync() => context.Set<ShoppingListSummaryReadItem>().SingleAsync();

	private Task<ShoppingListItemReadItem> ItemAsync(string name) =>
		context.Set<ShoppingListItemReadItem>().SingleAsync(item => item.Name == name);
}
