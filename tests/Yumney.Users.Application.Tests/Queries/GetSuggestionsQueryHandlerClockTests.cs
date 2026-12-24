using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Users.Application.Queries;
using SmartSolutionsLab.Yumney.Users.Application.Queries.Handlers;
using SmartSolutionsLab.Yumney.Users.Domain.UserActivity;
using Xunit;

namespace SmartSolutionsLab.Yumney.Users.Application.Tests.Queries;

public class GetSuggestionsQueryHandlerClockTests
{
	// 2026-12-16 is a Wednesday, 2026-12-19 a Saturday.
	private static readonly DateOnly Wednesday = new(2026, 12, 16);
	private static readonly DateOnly Saturday = new(2026, 12, 19);

	private readonly IUserActivityRepository activities = Substitute.For<IUserActivityRepository>();
	private readonly ICurrentUser currentUser = Substitute.For<ICurrentUser>();

	public GetSuggestionsQueryHandlerClockTests()
	{
		currentUser.UserId.Returns("user-123");
		ReturnsActivities();
	}

	[Theory]
	[InlineData(4, "snack_ideas", "meal_prep")]
	[InlineData(5, "breakfast_ideas", "quick_meals")]
	[InlineData(10, "breakfast_ideas", "quick_meals")]
	[InlineData(11, "lunch_recipes", "quick_meals")]
	[InlineData(14, "lunch_recipes", "quick_meals")]
	[InlineData(15, "whats_for_dinner", "30_min_recipes")]
	[InlineData(20, "whats_for_dinner", "30_min_recipes")]
	[InlineData(21, "snack_ideas", "meal_prep")]
	public async Task HandleAsync_OnAWeekday_SuggestsWhatFitsTheHour(int hour, string first, string second)
	{
		var result = await HandleAt(Wednesday, hour);

		result.Should().Equal(first, second);
	}

	[Fact]
	public async Task HandleAsync_OnTheWeekend_AddsMealPrepAndSomethingNew()
	{
		var result = await HandleAt(Saturday, 12);

		result.Should().Equal("lunch_recipes", "quick_meals", "meal_prep", "try_something_new");
	}

	[Fact]
	public async Task HandleAsync_ImportWithinTheLastHour_PutsCookingFirst()
	{
		var now = new DateTimeOffset(DateTime.UtcNow);
		ReturnsActivities(Activity(ActivityType.RecipeViewed), Activity(ActivityType.RecipeImported));

		var result = await HandleAt(now);

		result.Take(2).Should().Equal("cook_now", "add_to_shopping_list");
	}

	[Fact]
	public async Task HandleAsync_ImportOlderThanAnHour_KeepsTimeOfDaySuggestions()
	{
		var twoHoursLater = new DateTimeOffset(DateTime.UtcNow).AddHours(2);
		ReturnsActivities(Activity(ActivityType.RecipeImported));

		var result = await HandleAt(twoHoursLater);

		result.Should().NotContain(["cook_now", "add_to_shopping_list"]);
	}

	private static UserActivity Activity(ActivityType type) => UserActivity.Record(OwnerIdentifier.From("user-123"), type);

	private void ReturnsActivities(params UserActivity[] recent) =>
		activities.GetRecentAsync(Arg.Any<OwnerIdentifier>(), Arg.Any<ActivityLimit>(), Arg.Any<CancellationToken>())
			.Returns(recent);

	private Task<IReadOnlyList<string>> HandleAt(DateOnly day, int hour) =>
		HandleAt(new DateTimeOffset(day.ToDateTime(new TimeOnly(hour, 30)), TimeSpan.Zero));

	private async Task<IReadOnlyList<string>> HandleAt(DateTimeOffset now)
	{
		var handler = new GetSuggestionsQueryHandler(activities, currentUser, new FakeTimeProvider(now));

		var result = await handler.HandleAsync(new GetSuggestionsQuery());

		return result.ShouldSucceed().QuickActions;
	}
}
