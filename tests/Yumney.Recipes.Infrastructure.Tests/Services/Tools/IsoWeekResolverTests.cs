using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;
using SmartSolutionsLab.Yumney.Recipes.Extraction.Services;
using SmartSolutionsLab.Yumney.Recipes.Extraction.Services.Tools;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Infrastructure.Tests.Services.Tools;

public class IsoWeekResolverTests
{
	[Theory]
	[InlineData(2026, 12, 22, 2026, 52)]
	[InlineData(2027, 1, 1, 2026, 53)]
	[InlineData(2025, 12, 29, 2026, 1)]
	public async Task GetAsync_WithoutYearAndWeek_AsksForTheClocksIsoWeek(int year, int month, int day, int isoYear, int isoWeek)
	{
		var lookup = Substitute.For<IWeeklyPlanLookup>();
		var clock = new FakeTimeProvider(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero));
		var tool = new GetWeeklyPlanTool(lookup, new ChatToolContext(), clock);

		await tool.GetAsync(0, 0);

		await lookup.Received(1).GetForWeekAsync(isoYear, isoWeek, Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task GetAsync_WithYearAndWeek_IgnoresTheClock()
	{
		var lookup = Substitute.For<IWeeklyPlanLookup>();
		var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
		var tool = new GetWeeklyPlanTool(lookup, new ChatToolContext(), clock);

		await tool.GetAsync(2027, 3);

		await lookup.Received(1).GetForWeekAsync(2027, 3, Arg.Any<CancellationToken>());
	}
}
