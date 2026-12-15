using FluentAssertions;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.Foods;

public class FoodCatalogTests
{
	[Theory]
	[InlineData("Tomaten", "tomato")]
	[InlineData("Tomate", "tomato")]
	[InlineData("tomatoes", "tomato")]
	[InlineData("TOMATO", "tomato")]
	[InlineData("  Olivenöl ", "olive-oil")]
	[InlineData("Olivenoel", "olive-oil")]
	[InlineData("olive oil", "olive-oil")]
	[InlineData("Möhren", "carrot")]
	[InlineData("Moehre", "carrot")]
	[InlineData("Süßkartoffel", "sweet-potato")]
	[InlineData("limes", "lime")]
	[InlineData("Eier", "egg")]
	[InlineData("eggs", "egg")]
	public void KeyFor_KnownFoodInEitherLanguage_ReturnsTheSameKey(string name, string expectedKey)
	{
		FoodCatalog.KeyFor(name).Value.Should().Be(expectedKey);
	}

	[Theory]
	[InlineData("salt", "Salz")]
	[InlineData("pepper", "Pfeffer")]
	[InlineData("olive oil", "Olivenöl")]
	[InlineData("vegetable oil", "Pflanzenöl")]
	[InlineData("flour", "Mehl")]
	[InlineData("sugar", "Zucker")]
	[InlineData("butter", "Butter")]
	[InlineData("eggs", "Eier")]
	[InlineData("garlic", "Knoblauch")]
	[InlineData("onion", "Zwiebeln")]
	public void Find_EveryDefaultStaple_HasAGermanName(string staple, string expectedGermanName)
	{
		FoodCatalog.Find(staple)!.Names.German.Value.Should().Be(expectedGermanName);
	}

	[Fact]
	public void Find_Pepper_IsTheSpice()
	{
		FoodCatalog.Find("pepper")!.Category.Should().Be(IngredientCategory.Spices);
	}

	[Fact]
	public void Find_Peppers_AreTheVegetable()
	{
		FoodCatalog.Find("peppers")!.Key.Value.Should().Be("bell-pepper");
	}

	[Fact]
	public void Find_UnknownFood_ReturnsNull()
	{
		FoodCatalog.Find("Omas Spezialmischung").Should().BeNull();
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void Find_BlankName_ReturnsNull(string name)
	{
		FoodCatalog.Find(name).Should().BeNull();
	}

	[Fact]
	public void KeyFor_UnknownFood_DerivesTheKeyFromTheName()
	{
		FoodCatalog.KeyFor("  Omas   Spezialmischung ").Value.Should().Be("omas spezialmischung");
	}

	[Fact]
	public void All_EveryFood_IsFoundByItsOwnKey()
	{
		FoodCatalog.All.Should().OnlyContain(food => FoodCatalog.Find(food.Key.Value) == food);
	}

	[Fact]
	public void All_Keys_AreUnique()
	{
		FoodCatalog.All.Select(food => food.Key).Should().OnlyHaveUniqueItems();
	}
}
