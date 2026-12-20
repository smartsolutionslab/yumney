using FluentAssertions;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.Shared.Guards;
using Xunit;

namespace SmartSolutionsLab.Yumney.MealPlan.Domain.Tests.WeeklyPlan;

public class WeekIdentifierTests
{
	[Fact]
	public void From_ValidYearAndWeek_CreatesInstance()
	{
		var week = WeekIdentifier.From(2026, 15);

		week.Year.Should().Be(2026);
		week.WeekNumber.Should().Be(15);
		week.Value.Should().Be("2026-W15");
	}

	[Fact]
	public void From_SingleDigitWeek_PadsWithZero()
	{
		var week = WeekIdentifier.From(2026, 3);

		week.Value.Should().Be("2026-W03");
	}

	[Theory]
	[InlineData(2019)]
	[InlineData(2101)]
	public void From_InvalidYear_ThrowsGuardException(int year)
	{
		var act = () => WeekIdentifier.From(year, 1);

		act.Should().Throw<GuardException>();
	}

	[Theory]
	[InlineData(0)]
	[InlineData(54)]
	public void From_InvalidWeekNumber_ThrowsGuardException(int week)
	{
		var act = () => WeekIdentifier.From(2026, week);

		act.Should().Throw<GuardException>();
	}

	[Fact]
	public void From_BoundaryValues_Succeeds()
	{
		WeekIdentifier.From(2020, 1).Year.Should().Be(2020);
		WeekIdentifier.From(2100, 53).WeekNumber.Should().Be(53);
	}

	[Fact]
	public void Equality_SameValues_AreEqual()
	{
		var a = WeekIdentifier.From(2026, 15);
		var b = WeekIdentifier.From(2026, 15);

		a.Should().Be(b);
	}

	[Fact]
	public void Equality_DifferentValues_AreNotEqual()
	{
		var a = WeekIdentifier.From(2026, 15);
		var b = WeekIdentifier.From(2026, 16);

		a.Should().NotBe(b);
	}

	[Fact]
	public void ImplicitConversion_ReturnsValueString()
	{
		string value = WeekIdentifier.From(2026, 15);

		value.Should().Be("2026-W15");
	}

	[Fact]
	public void Current_ReturnsNonNull()
	{
		var current = WeekIdentifier.Current();

		current.Year.Should().BeGreaterThanOrEqualTo(2020);
		current.WeekNumber.Should().BeInRange(1, 53);
	}

	[Theory]
	[InlineData("2026-W15", 2026, 15)]
	[InlineData("2026-W03", 2026, 3)]
	[InlineData("2026-W53", 2026, 53)]
	public void From_CanonicalString_ParsesYearAndWeek(string value, int year, int weekNumber)
	{
		var week = WeekIdentifier.From(value);

		week.Year.Should().Be(year);
		week.WeekNumber.Should().Be(weekNumber);
		week.Value.Should().Be(value);
	}

	[Theory]
	[InlineData("2026-15")]
	[InlineData("2026W15")]
	[InlineData("2026-W15-W2")]
	[InlineData("abcd-W15")]
	[InlineData("2026-Wxx")]
	public void From_MalformedString_ThrowsFormatException(string value)
	{
		var act = () => WeekIdentifier.From(value);

		act.Should().Throw<FormatException>().WithMessage($"*'{value}'*");
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void From_BlankString_ThrowsGuardException(string value)
	{
		var act = () => WeekIdentifier.From(value);

		act.Should().Throw<GuardException>();
	}

	[Theory]
	[InlineData(2025, 12, 29, 2026, 1)] // Monday: ISO week 1 of 2026 starts in December
	[InlineData(2026, 12, 31, 2026, 53)] // Thursday: 2026 has 53 ISO weeks
	[InlineData(2027, 1, 1, 2026, 53)] // Friday: still the last week of 2026
	[InlineData(2027, 1, 3, 2026, 53)] // Sunday: still the last week of 2026
	[InlineData(2027, 1, 4, 2027, 1)] // Monday: first week of 2027
	[InlineData(2022, 1, 2, 2021, 52)] // Sunday: last week of 2021 (52 weeks)
	[InlineData(2026, 1, 1, 2026, 1)] // Thursday: first week of its own year
	[InlineData(2026, 6, 15, 2026, 25)] // mid-year, no year adjustment
	public void FromDate_AroundYearBoundaries_AssignsTheWeekToTheRightYear(
		int year, int month, int day, int expectedYear, int expectedWeek)
	{
		var week = WeekIdentifier.FromDate(new DateOnly(year, month, day));

		week.Year.Should().Be(expectedYear);
		week.WeekNumber.Should().Be(expectedWeek);
	}

	[Fact]
	public void FromDate_ReturnsCorrectWeek()
	{
		var date = new DateOnly(2026, 4, 13); // Known Monday in week 16
		var week = WeekIdentifier.FromDate(date);

		week.Year.Should().Be(2026);
		week.WeekNumber.Should().BeInRange(15, 16);
	}
}
