using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Shopping;

[Collection(AspireCollection.Name)]
public class PantryStockFlowTests(AspireFixture fixture)
{
	private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

	[Fact]
	public async Task CheckOff_SameFoodInGermanAndEnglish_ShowsOnePantryEntryWithBothNames()
	{
		using var client = await fixture.CreateAuthenticatedClientAsync("shopping-api");

		await CreateListAndCheckOffAsync(client, "Kartoffeln", 2m, "kg");
		await CreateListAndCheckOffAsync(client, "potatoes", 1m, "kg");

		await Eventually.AssertAsync(async () =>
		{
			var potatoes = (await GetPantryAsync(client))
				.Where(item => item.GetProperty("unit").GetString() == "kg"
					&& item.GetProperty("names").ValueKind == JsonValueKind.Object
					&& item.GetProperty("names").GetProperty("english").GetString() == "potatoes")
				.ToList();

			potatoes.Should().ContainSingle()
				.Which.GetProperty("quantity").GetDecimal().Should().Be(3m);
		});
	}

	[Fact]
	public async Task Uncheck_AfterCheckOff_RemovesTheItemFromThePantry()
	{
		using var client = await fixture.CreateAuthenticatedClientAsync("shopping-api");

		var (listId, itemId) = await CreateListAndCheckOffAsync(client, "Zucchini", 3m, "Stück");
		var uncheck = await client.PutAsJsonAsync($"/api/v1/shopping-lists/{listId}/items/{itemId}/check", new { isChecked = false });
		uncheck.StatusCode.Should().Be(HttpStatusCode.NoContent);

		await Eventually.AssertAsync(async () =>
			(await GetPantryAsync(client))
				.Should().NotContain(item => item.GetProperty("itemName").GetString() == "Zucchini"
					&& item.GetProperty("unit").GetString() == "Stück"));
	}

	private static async Task<(Guid ListId, Guid ItemId)> CreateListAndCheckOffAsync(HttpClient client, string name, decimal amount, string unit)
	{
		var createResponse = await client.PostAsJsonAsync(
			"/api/v1/shopping-lists",
			new { title = $"Pantry {name}", items = new[] { new { name, amount, unit } } });
		createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
		var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
		var listId = created.GetProperty("identifier").GetGuid();
		var itemId = created.GetProperty("items")[0].GetProperty("identifier").GetGuid();

		var check = await client.PutAsJsonAsync($"/api/v1/shopping-lists/{listId}/items/{itemId}/check", new { isChecked = true });
		check.StatusCode.Should().Be(HttpStatusCode.NoContent);

		return (listId, itemId);
	}

	private static async Task<List<JsonElement>> GetPantryAsync(HttpClient client)
	{
		var response = await client.GetAsync("/api/v1/shopping-lists/balance");
		response.EnsureSuccessStatusCode();
		var balance = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
		return [.. balance.GetProperty("items").EnumerateArray()];
	}
}
