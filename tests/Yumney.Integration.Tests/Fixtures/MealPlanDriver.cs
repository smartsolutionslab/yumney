using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;

/// <summary>
/// Drives one week of the meal plan API. Tests share one user and one database, so every
/// test class uses a week of its own.
/// </summary>
/// <param name="mealplanClient">Authenticated client for the meal plan API.</param>
/// <param name="week">ISO week of the current year that the test works on.</param>
public sealed class MealPlanDriver(HttpClient mealplanClient, int week)
{
	private const int Dinner = 0;
	private const int Cooked = 1;

	private static readonly TimeSpan ProjectionTimeout = TimeSpan.FromSeconds(15);

	private readonly string weekPath = $"/api/v1/meal-plans/{DateTime.UtcNow.Year}/w/{week}";

	public async Task AssignDinnerAsync(DayOfWeek day, Guid recipeIdentifier, string recipeTitle, int servings)
	{
		var response = await mealplanClient.PostAsJsonAsync($"{weekPath}/slots", new
		{
			day,
			recipeIdentifier,
			recipeTitle,
			mealType = Dinner,
			servings,
		});
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	public Task WaitForPlannedRecipesAsync(params string[] recipeTitles) =>
		Eventually.AssertAsync(
			async () =>
			{
				var planned = await GetJsonAsync($"{weekPath}/planned-recipes");
				RecipeTitles(planned, "recipes").Should().Contain(recipeTitles);
			},
			ProjectionTimeout);

	public async Task ConfirmDinnerCookedAsync(DayOfWeek day)
	{
		var response = await mealplanClient.PutAsJsonAsync($"{weekPath}/slots/confirm", new { day, mealType = Dinner, state = Cooked });
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	public async Task<JsonElement> GenerateShoppingListAsync()
	{
		var response = await mealplanClient.PostAsync($"{weekPath}/generate-shopping-list", content: null);
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		return await response.Content.ReadFromJsonAsync<JsonElement>(AspireFixture.JsonOptions);
	}

	public async Task AssertHistoryContainsAsync(string recipeTitle)
	{
		var history = await GetJsonAsync($"/api/v1/meal-plans/history/search?term={Uri.EscapeDataString(recipeTitle)}");
		RecipeTitles(history, "items").Should().Contain(recipeTitle);
	}

	public Task WaitForHistoryAsync(string recipeTitle) =>
		Eventually.AssertAsync(() => AssertHistoryContainsAsync(recipeTitle), ProjectionTimeout);

	private static List<string?> RecipeTitles(JsonElement body, string collection) =>
		body.GetProperty(collection).EnumerateArray()
			.Select(entry => entry.GetProperty("recipeTitle").GetString())
			.ToList();

	private async Task<JsonElement> GetJsonAsync(string path)
	{
		var response = await mealplanClient.GetAsync(path);
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		return await response.Content.ReadFromJsonAsync<JsonElement>(AspireFixture.JsonOptions);
	}
}
