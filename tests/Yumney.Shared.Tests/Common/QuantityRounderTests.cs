using System.Globalization;
using FluentAssertions;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.Common;

public class QuantityRounderTests
{
	[Theory]
	[InlineData(0.25, "piece", 1)]
	[InlineData(1.1, "can", 2)]
	[InlineData(2.5, null, 3)]
	[InlineData(0.3, "clove", 1)]
	[InlineData(1.5, "unknown-unit", 2)]
	public void RoundUp_CountUnit_RoundsUpToWholeNumber(double input, string? unit, double expected)
	{
		QuantityRounder.RoundUp(Exact(input), unit).DisplayQuantity.Should().Be(Exact(expected));
	}

	[Theory]
	[InlineData(0.25, "kg", 0.25)]
	[InlineData(0.3, "l", 0.3)]
	[InlineData(0.31, "kg", 0.35)]
	[InlineData(1.23, "kg", 1.3)]
	[InlineData(5.3, "L", 5.3)]
	[InlineData(2.01, "l", 2.1)]
	public void RoundUp_LargeMetricUnit_RoundsUpToSmallDecimalStep(double input, string unit, double expected)
	{
		QuantityRounder.RoundUp(Exact(input), unit).DisplayQuantity.Should().Be(Exact(expected));
	}

	[Theory]
	[InlineData(0.4, "g", 1)]
	[InlineData(42.3, "g", 43)]
	[InlineData(187.5, "ml", 190)]
	[InlineData(1001, "g", 1010)]
	[InlineData(2.5, "cl", 3)]
	[InlineData(1.2, "dl", 1.5)]
	public void RoundUp_SmallMetricUnit_RoundsUpToMagnitudeStep(double input, string unit, double expected)
	{
		QuantityRounder.RoundUp(Exact(input), unit).DisplayQuantity.Should().Be(Exact(expected));
	}

	[Theory]
	[InlineData(0.25, "tsp", 0.25)]
	[InlineData(0.5, "tbsp", 0.5)]
	[InlineData(0.3, "tsp", 0.5)]
	[InlineData(1.1, "pinch", 1.25)]
	[InlineData(0.6, "cup", 0.75)]
	public void RoundUp_SpoonUnit_KeepsQuarterSteps(double input, string unit, double expected)
	{
		QuantityRounder.RoundUp(Exact(input), unit).DisplayQuantity.Should().Be(Exact(expected));
	}

	[Theory]
	[InlineData(0.3, "lb", 0.5)]
	[InlineData(1.2, "oz", 1.5)]
	[InlineData(3.7, "fl oz", 4)]
	public void RoundUp_ImperialUnit_RoundsUpToFractionStep(double input, string unit, double expected)
	{
		QuantityRounder.RoundUp(Exact(input), unit).DisplayQuantity.Should().Be(Exact(expected));
	}

	[Fact]
	public void RoundUp_FractionalQuantity_KeepsExactValueAndFlagsRounding()
	{
		var result = QuantityRounder.RoundUp(0.31m, "kg");

		result.ExactQuantity.Should().Be(0.31m);
		result.WasRounded.Should().BeTrue();
	}

	[Theory]
	[InlineData(2, "piece")]
	[InlineData(0.25, "tsp")]
	[InlineData(0.5, "kg")]
	public void RoundUp_AmountAlreadyOnStep_NoRounding(double input, string unit)
	{
		var result = QuantityRounder.RoundUp(Exact(input), unit);

		result.DisplayQuantity.Should().Be(Exact(input));
		result.WasRounded.Should().BeFalse();
	}

	[Fact]
	public void RoundUp_QuarterStep_HasNoTrailingZeros()
	{
		QuantityRounder.RoundUp(0.8m, "tsp").DisplayQuantity.ToString(CultureInfo.InvariantCulture)
			.Should().Be("1");
	}

	[Fact]
	public void RoundUp_Zero_ReturnsZero()
	{
		var result = QuantityRounder.RoundUp(0, "piece");

		result.DisplayQuantity.Should().Be(0);
		result.WasRounded.Should().BeFalse();
	}

	[Fact]
	public void RoundUp_Negative_ReturnsAsIs()
	{
		var result = QuantityRounder.RoundUp(-1, "l");

		result.DisplayQuantity.Should().Be(-1);
		result.WasRounded.Should().BeFalse();
	}

	[Theory]
	[InlineData(0.25, 1, "tsp", 0.25)]
	[InlineData(0.25, 1, "piece", 0.25)]
	[InlineData(0.5, 1, null, 0.5)]
	[InlineData(0.001, 1, "g", 0.01)]
	public void RoundScaled_SmallAmount_NeverBecomesZero(double scaled, double original, string? unit, double expected)
	{
		QuantityRounder.RoundScaled(Exact(scaled), Exact(original), unit).Should().Be(Exact(expected));
	}

	[Theory]
	[InlineData(2.5, 5, null, 3)]
	[InlineData(1.5, 3, "piece", 2)]
	[InlineData(66.5, 133, "g", 67)]
	[InlineData(1.125, 1.5, "tbsp", 1.13)]
	[InlineData(1.875, 1.25, "cup", 1.88)]
	public void RoundScaled_Midpoint_RoundsHalfAwayFromZero(double scaled, double original, string? unit, double expected)
	{
		QuantityRounder.RoundScaled(Exact(scaled), Exact(original), unit).Should().Be(Exact(expected));
	}

	[Theory]
	[InlineData(1.5, 1, "tbsp", 1.5)]
	[InlineData(1.5, 1, "kg", 1.5)]
	[InlineData(0.67, 2, "l", 0.67)]
	[InlineData(41.666, 125, "g", 42)]
	[InlineData(2.25, 3, null, 2)]
	public void RoundScaled_WholeNumberOriginal_StaysWholeOnlyForCountAndFineMetricUnits(
		double scaled,
		double original,
		string? unit,
		double expected)
	{
		QuantityRounder.RoundScaled(Exact(scaled), Exact(original), unit).Should().Be(Exact(expected));
	}

	[Fact]
	public void RoundScaled_Zero_ReturnsZero()
	{
		QuantityRounder.RoundScaled(0m, 1m, "g").Should().Be(0m);
	}

	// InlineData can only carry doubles; going through the shortest string form keeps 0.3 as 0.3m.
	private static decimal Exact(double value) =>
		decimal.Parse(value.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
