using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;

/// <summary>Steps on the recipes API that several tests need to set up their data.</summary>
public static class RecipesApiExtensions
{
	public static async Task<Guid> SaveRecipeAsync(
		this HttpClient recipesClient,
		string title,
		int? servings = null,
		params (string Name, decimal Amount, string Unit)[] ingredients)
	{
		if (ingredients.Length == 0) ingredients = [("Water", 1m, "l")];

		var response = await recipesClient.PostAsJsonAsync("/api/v1/recipes", new
		{
			title,
			ingredients = ingredients.Select(ingredient => new { name = ingredient.Name, amount = ingredient.Amount, unit = ingredient.Unit }),
			steps = new[] { new { number = 1, description = "Cook." } },
			servings,
		});
		response.StatusCode.Should().Be(HttpStatusCode.Created);

		var body = await response.Content.ReadFromJsonAsync<JsonElement>(AspireFixture.JsonOptions);
		return body.GetProperty("identifier").GetGuid();
	}

	public static async Task DeleteRecipeAsync(this HttpClient recipesClient, Guid recipeIdentifier)
	{
		var response = await recipesClient.DeleteAsync($"/api/v1/recipes/{recipeIdentifier}");
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
	}
}
