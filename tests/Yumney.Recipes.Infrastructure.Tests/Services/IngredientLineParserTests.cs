using FluentAssertions;
using SmartSolutionsLab.Yumney.Recipes.Application.DTOs;
using SmartSolutionsLab.Yumney.Recipes.Extraction.Services;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Infrastructure.Tests.Services;

public class IngredientLineParserTests
{
	[Theory]
	[InlineData("200 g Mehl", "Mehl", 200, "g")]
	[InlineData("500g Pellkartoffeln", "Pellkartoffeln", 500, "g")]
	[InlineData("3 EL Essig", "Essig", 3, "tbsp")]
	[InlineData("2 Esslöffel Olivenöl", "Olivenöl", 2, "tbsp")]
	[InlineData("1 Messerspitze Muskat", "Muskat", 1, "Msp.")]
	[InlineData("1 Becher Sahne", "Sahne", 1, "Becher")]
	[InlineData("1 TL Salz", "Salz", 1, "tsp")]
	[InlineData("1 Prise Zucker", "Zucker", 1, "pinch")]
	[InlineData("0,5 l Milch", "Milch", 0.5, "l")]
	[InlineData("1.5 kg Rindfleisch", "Rindfleisch", 1.5, "kg")]
	[InlineData("2 Zehen Knoblauch", "Knoblauch", 2, "clove")]
	[InlineData("1 Dose gehackte Tomaten", "gehackte Tomaten", 1, "can")]
	[InlineData("1 Bund Petersilie", "Petersilie", 1, "bunch")]
	[InlineData("1 Pck. Backpulver", "Backpulver", 1, "pack")]
	[InlineData("2 cups of flour", "flour", 2, "cup")]
	[InlineData("1 fl oz cream", "cream", 1, "fl oz")]
	[InlineData("3 tablespoons olive oil", "olive oil", 3, "tbsp")]
	public void Parse_LineWithAmountAndUnit_SplitsThem(string line, string name, double amount, string unit)
	{
		var result = IngredientLineParser.Parse(line);

		result.Should().Be(new ExtractedIngredientDto(name, (decimal)amount, unit));
	}

	[Theory]
	[InlineData("2 Eier", "Eier", 2)]
	[InlineData("1 Zwiebel", "Zwiebel", 1)]
	[InlineData("3 large eggs", "large eggs", 3)]
	public void Parse_CountWithoutUnit_KeepsUnitEmpty(string line, string name, double amount)
	{
		var result = IngredientLineParser.Parse(line);

		result.Should().Be(new ExtractedIngredientDto(name, (decimal)amount, null));
	}

	[Theory]
	[InlineData("½ TL Salz", 0.5)]
	[InlineData("1 ½ EL Öl", 1.5)]
	[InlineData("1½ EL Öl", 1.5)]
	[InlineData("1/2 TL Salz", 0.5)]
	[InlineData("1 1/2 EL Öl", 1.5)]
	[InlineData("¼ TL Pfeffer", 0.25)]
	public void Parse_Fraction_ReadsDecimalAmount(string line, double amount)
	{
		var result = IngredientLineParser.Parse(line);

		result.Amount.Should().Be((decimal)amount);
	}

	[Theory]
	[InlineData("2-3 Zehen Knoblauch")]
	[InlineData("2 – 3 Zehen Knoblauch")]
	[InlineData("2 bis 3 Zehen Knoblauch")]
	public void Parse_Range_UsesUpperBound(string line)
	{
		var result = IngredientLineParser.Parse(line);

		result.Should().Be(new ExtractedIngredientDto("Knoblauch", 3m, "clove"));
	}

	[Theory]
	[InlineData("Salz und Pfeffer")]
	[InlineData("etwas Butter zum Braten")]
	[InlineData("2 x 200 g Hackfleisch")]
	[InlineData("200 g")]
	public void Parse_LineWithoutLeadingQuantity_KeepsWholeLineAsName(string line)
	{
		var result = IngredientLineParser.Parse(line);

		result.Should().Be(new ExtractedIngredientDto(line, null, null));
	}

	[Fact]
	public void Parse_LeadingNote_MovesItBehindTheName()
	{
		var result = IngredientLineParser.Parse("1 Dose (400 g) Kichererbsen");

		result.Should().Be(new ExtractedIngredientDto("Kichererbsen (400 g)", 1m, "can"));
	}

	[Fact]
	public void Normalize_QuantityOnlyInName_SplitsItOff()
	{
		var result = IngredientLineParser.Normalize(new ExtractedIngredientDto("200 g Mehl", null, null));

		result.Should().Be(new ExtractedIngredientDto("Mehl", 200m, "g"));
	}

	[Fact]
	public void Normalize_StructuredIngredient_UnifiesUnitSpelling()
	{
		var result = IngredientLineParser.Normalize(new ExtractedIngredientDto("Mehl", 200m, "Gramm"));

		result.Should().Be(new ExtractedIngredientDto("Mehl", 200m, "g"));
	}

	[Fact]
	public void Normalize_UnknownUnit_KeepsItTrimmed()
	{
		var result = IngredientLineParser.Normalize(new ExtractedIngredientDto("Hefe", 1m, " Würfelchen "));

		result.Unit.Should().Be("Würfelchen");
	}
}
