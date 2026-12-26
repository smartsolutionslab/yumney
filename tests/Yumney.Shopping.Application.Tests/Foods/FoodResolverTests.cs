using FluentAssertions;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Tests.Foods;

public class FoodResolverTests
{
	private static readonly ItemName Tomaten = ItemName.From("Tomaten");
	private static readonly ItemName VineTomatoes = ItemName.From("Rispentomaten");
	private static readonly ItemName Mystery = ItemName.From("Omas Spezialmischung");
	private static readonly ResolvedFood VineTomato = new(FoodKey.From("vine-tomato"), FoodNames.Of("Rispentomaten", "vine tomatoes"), null);

	private readonly IFoodAliasRepository aliases = Substitute.For<IFoodAliasRepository>();
	private readonly IFoodInterpreter interpreter = Substitute.For<IFoodInterpreter>();
	private readonly FoodResolver resolver;

	public FoodResolverTests()
	{
		Remembered([]);
		Interprets([]);
		resolver = new FoodResolver(aliases, interpreter);
	}

	[Fact]
	public async Task ResolveAsync_CatalogFood_UsesTheCatalogKey()
	{
		var food = await resolver.ResolveAsync(Tomaten);

		food.Should().Be(new ResolvedFood(FoodKey.From("tomato"), FoodNames.Of("Tomaten", "tomatoes"), IngredientCategory.Produce));
	}

	[Fact]
	public async Task ResolveManyAsync_OnlyCatalogFoods_AsksNeitherStoreNorModel()
	{
		await resolver.ResolveManyAsync([Tomaten]);

		await aliases.DidNotReceiveWithAnyArgs().FindManyAsync(default!, default);
	}

	[Fact]
	public async Task ResolveAsync_RememberedName_IsNotSentToTheModel()
	{
		Remembered(new() { [VineTomatoes] = VineTomato });

		await resolver.ResolveAsync(VineTomatoes);

		await interpreter.DidNotReceiveWithAnyArgs().InterpretAsync(default!, default);
	}

	[Fact]
	public async Task ResolveAsync_RememberedName_ReturnsTheRememberedFood()
	{
		Remembered(new() { [VineTomatoes] = VineTomato });

		var food = await resolver.ResolveAsync(VineTomatoes);

		food.Should().Be(VineTomato);
	}

	[Fact]
	public async Task ResolveAsync_NameTheModelIdentifies_ReturnsTheModelsFood()
	{
		Interprets(new() { [VineTomatoes] = VineTomato });

		var food = await resolver.ResolveAsync(VineTomatoes);

		food.Should().Be(VineTomato);
	}

	[Fact]
	public async Task ResolveAsync_NameTheModelIdentifies_IsRemembered()
	{
		Interprets(new() { [VineTomatoes] = VineTomato });

		await resolver.ResolveAsync(VineTomatoes);

		await aliases.Received(1).RememberAsync(
			Arg.Is<IReadOnlyDictionary<ItemName, ResolvedFood>>(learned => learned[VineTomatoes] == VineTomato),
			Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task ResolveAsync_ModelNamesACatalogFood_TheCatalogWins()
	{
		var plainTomato = new ResolvedFood(FoodKey.From("tomato"), FoodNames.Of("Tomate", "tomato"), null);
		Interprets(new() { [VineTomatoes] = plainTomato });

		var food = await resolver.ResolveAsync(VineTomatoes);

		food.Should().Be(new ResolvedFood(FoodKey.From("tomato"), FoodNames.Of("Tomaten", "tomatoes"), IngredientCategory.Produce));
	}

	[Fact]
	public async Task ResolveAsync_NameNobodyKnows_KeepsAKeyOfItsOwn()
	{
		var food = await resolver.ResolveAsync(Mystery);

		food.Should().Be(new ResolvedFood(FoodKey.From("omas spezialmischung"), null, null));
	}

	[Fact]
	public async Task ResolveAsync_NameNobodyKnows_IsNotRemembered()
	{
		await resolver.ResolveAsync(Mystery);

		await aliases.DidNotReceiveWithAnyArgs().RememberAsync(default!, default);
	}

	[Fact]
	public async Task ResolveManyAsync_MixedNames_ResolvesEveryName()
	{
		Interprets(new() { [VineTomatoes] = VineTomato });

		var foods = await resolver.ResolveManyAsync([Tomaten, VineTomatoes, Mystery]);

		foods.Keys.Should().BeEquivalentTo([Tomaten, VineTomatoes, Mystery]);
	}

	[Fact]
	public async Task ResolveManyAsync_SeveralUnknownNames_AsksTheModelOnce()
	{
		await resolver.ResolveManyAsync([VineTomatoes, Mystery]);

		await interpreter.Received(1).InterpretAsync(
			Arg.Is<IReadOnlyCollection<ItemName>>(names => names.Count == 2),
			Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task ResolveKnownAsync_MixedNames_UsesCatalogAndMemoryWithoutAskingTheModel()
	{
		Remembered(new() { [VineTomatoes] = VineTomato });

		var foods = await resolver.ResolveKnownAsync([Tomaten, VineTomatoes, Mystery]);

		foods[Tomaten].Key.Value.Should().Be("tomato");
		foods[VineTomatoes].Should().Be(VineTomato);
		foods[Mystery].Should().Be(ResolvedFood.Unknown(Mystery));
		await interpreter.DidNotReceiveWithAnyArgs().InterpretAsync(default!, default);
	}

	private void Remembered(Dictionary<ItemName, ResolvedFood> foods) =>
		aliases.FindManyAsync(Arg.Any<IReadOnlyCollection<ItemName>>(), Arg.Any<CancellationToken>()).Returns(foods);

	private void Interprets(Dictionary<ItemName, ResolvedFood> foods) =>
		interpreter.InterpretAsync(Arg.Any<IReadOnlyCollection<ItemName>>(), Arg.Any<CancellationToken>()).Returns(foods);
}
