using System.Net.Http.Json;
using System.Text.Json;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;

/// <summary>Steps on the shopping API that several tests need to set up their data.</summary>
public static class ShoppingApiExtensions
{
	public static async Task<Guid> CreateShoppingListAsync(this HttpClient shoppingClient, Guid recipeIdentifier)
	{
		var response = await shoppingClient.PostAsJsonAsync("/api/v1/shopping-lists/", new
		{
			title = $"List-{Guid.NewGuid():N}",
			items = new[] { new { name = "Water", amount = 1m, unit = "l" } },
			recipeIdentifier,
		});
		response.EnsureSuccessStatusCode();

		var body = await response.Content.ReadFromJsonAsync<JsonElement>(AspireFixture.JsonOptions);
		return body.GetProperty("identifier").GetGuid();
	}
}
