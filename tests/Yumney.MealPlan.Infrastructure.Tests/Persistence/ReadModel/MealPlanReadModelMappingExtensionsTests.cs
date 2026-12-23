using FluentAssertions;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;
using Xunit;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Tests.Persistence.ReadModel;

public class MealPlanReadModelMappingExtensionsTests
{
	[Fact]
	public void ToHistoryEntryDto_PreservesNullableRecipeIdentifier()
	{
		var row = ReadItem(recipeIdentifier: null, recipeTitle: null);

		var dto = row.ToHistoryEntryDto();

		dto.RecipeIdentifier.Should().BeNull();
		dto.RecipeTitle.Should().Be(string.Empty);
	}

	[Fact]
	public void ToHistoryEntryDtos_PreservesInputOrder()
	{
		var firstId = Guid.NewGuid();
		var secondId = Guid.NewGuid();
		var rows = new[]
		{
			ReadItem(week: "2026-W18", recipeIdentifier: firstId, recipeTitle: "A"),
			ReadItem(week: "2026-W19", recipeIdentifier: secondId, recipeTitle: "B"),
		};

		var dtos = rows.ToHistoryEntryDtos();

		dtos.Should().HaveCount(2);
		dtos[0].Week.Should().Be("2026-W18");
		dtos[0].RecipeIdentifier.Should().Be(firstId);
		dtos[1].Week.Should().Be("2026-W19");
		dtos[1].RecipeIdentifier.Should().Be(secondId);
	}

	private static MealPlanSlotReadItem ReadItem(
		string day = nameof(DayOfWeek.Monday),
		string mealType = nameof(MealType.Dinner),
		string contentType = nameof(SlotContentType.Recipe),
		string state = nameof(MealState.Planned),
		Guid? recipeIdentifier = null,
		string? recipeTitle = null,
		int servings = 4,
		string? freetextLabel = null,
		string? leftoverLabel = null,
		string week = "2026-W18") =>
		new()
		{
			Id = Guid.NewGuid(),
			OwnerId = "owner-test",
			Week = week,
			Day = day,
			MealType = mealType,
			ContentType = contentType,
			State = state,
			RecipeIdentifier = recipeIdentifier,
			RecipeTitle = recipeTitle,
			Servings = servings,
			FreetextLabel = freetextLabel,
			LeftoverLabel = leftoverLabel,
			LastUpdated = DateTime.UtcNow,
		};
}
