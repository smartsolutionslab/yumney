using FluentAssertions;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Tests.DTOs;

public class IngredientBalanceMappingExtensionsTests
{
	[Fact]
	public void ToStapleBalanceItem_ProjectsCategoryAndNameWithStapleSource()
	{
		var category = IngredientCategory.From("pantry");

		var item = category.ToStapleBalanceItem("Flour", null);

		item.ItemName.Should().Be("Flour");
		item.Category.Should().Be("pantry");
		item.Source.Should().Be(IngredientBalanceSource.Staple);
		item.Quantity.Should().BeNull();
		item.Unit.Should().BeNull();
		item.Freshness.Should().Be(Freshness.NotTracked);
	}

	[Fact]
	public void ToStapleBalanceItem_WithNames_CarriesBothLanguages()
	{
		var item = IngredientCategory.Spices.ToStapleBalanceItem("salt", FoodNames.Of("Salz", "salt"));

		item.Names.Should().Be(new FoodNamesDto("Salz", "salt"));
	}

	[Fact]
	public void Named_AddsNamesWithoutTouchingTheRest()
	{
		var item = new IngredientBalanceItemDto("Tomaten", 500m, "g", "produce", IngredientBalanceSource.AtHome);

		var named = item.Named(FoodNames.Of("Tomaten", "tomatoes"));

		named.Should().Be(item with { Names = new FoodNamesDto("Tomaten", "tomatoes") });
	}

	[Fact]
	public void ToBalanceDto_WrapsItemListInBalanceDto()
	{
		IReadOnlyList<IngredientBalanceItemDto> items =
		[
			IngredientCategory.From("pantry").ToStapleBalanceItem("Flour", null),
			IngredientCategory.From("spices").ToStapleBalanceItem("Salt", null),
		];

		var dto = items.ToBalanceDto();

		dto.Items.Should().BeSameAs(items);
	}

	[Fact]
	public void ToBalanceDto_EmptyItems_YieldsDtoWithEmptyItems()
	{
		IReadOnlyList<IngredientBalanceItemDto> items = [];

		var dto = items.ToBalanceDto();

		dto.Items.Should().BeEmpty();
	}
}
