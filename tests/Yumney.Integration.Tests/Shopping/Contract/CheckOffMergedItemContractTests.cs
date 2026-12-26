using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Shopping.Contract;

/// <summary>
/// Contract tests for ticking items off the merged list (PUT /shopping-lists/items/check) and for
/// reading the shopping-mode state (GET /shopping-lists/shopping-mode). The merged list is an async
/// projection, so its assertions poll.
/// </summary>
/// <param name="fixture">Shared Aspire host with all modules running.</param>
[Collection(AspireCollection.Name)]
public class CheckOffMergedItemContractTests(AspireFixture fixture) : IAsyncLifetime
{
	private const string ItemsEndpoint = "/api/v1/shopping-lists/items";
	private const string CheckEndpoint = "/api/v1/shopping-lists/items/check";
	private const string MergedEndpoint = "/api/v1/shopping-lists/merged";
	private const string ShoppingModeEndpoint = "/api/v1/shopping-lists/shopping-mode";

	private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

	public Task InitializeAsync() => Task.CompletedTask;

	public async Task DisposeAsync()
	{
		var userId = await fixture.GetTestUserIdAsync();
		await fixture.ResetShoppingEventStoreAsync(OwnerIdentifier.From(userId));
		await fixture.ResetShoppingReadModelAsync(userId);
	}

	[Fact]
	public async Task CheckOff_ItemOnMergedList_MarksItBought()
	{
		using var client = await fixture.CreateAuthenticatedClientAsync("shopping-api");
		await AddItemAsync(client, "Haferdrink", 2m, "L");

		var response = await client.PutAsJsonAsync(CheckEndpoint, new { name = "Haferdrink", unit = "L", isChecked = true });

		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		await Eventually.AssertAsync(async () =>
			(await IsBoughtAsync(client, "Haferdrink")).Should().Be(true));
	}

	[Fact]
	public async Task Uncheck_AfterCheckOff_ReopensTheItem()
	{
		using var client = await fixture.CreateAuthenticatedClientAsync("shopping-api");
		await AddItemAsync(client, "Pastinaken", 3m, "Stück");
		await client.PutAsJsonAsync(CheckEndpoint, new { name = "Pastinaken", unit = "Stück", isChecked = true });
		await Eventually.AssertAsync(async () =>
			(await IsBoughtAsync(client, "Pastinaken")).Should().Be(true));

		await client.PutAsJsonAsync(CheckEndpoint, new { name = "Pastinaken", unit = "Stück", isChecked = false });

		await Eventually.AssertAsync(async () =>
			(await IsBoughtAsync(client, "Pastinaken")).Should().Be(false));
	}

	[Fact]
	public async Task Add_AfterCheckOff_PutsTheItemBackOnTheListWithTheNewAmount()
	{
		using var client = await fixture.CreateAuthenticatedClientAsync("shopping-api");
		await AddItemAsync(client, "Sojajoghurt", 4m, "Becher");
		await client.PutAsJsonAsync(CheckEndpoint, new { name = "Sojajoghurt", unit = "Becher", isChecked = true });

		await AddItemAsync(client, "Sojajoghurt", 1m, "Becher");

		await Eventually.AssertAsync(async () =>
		{
			var item = await FindAsync(client, "Sojajoghurt");
			item.Should().NotBeNull();
			item!.Value.GetProperty("isBought").GetBoolean().Should().BeFalse();
			item.Value.GetProperty("totalQuantity").GetDecimal().Should().Be(1m);
		});
	}

	[Fact]
	public async Task CheckOff_EmptyName_Returns422ValidationProblem()
	{
		using var client = await fixture.CreateAuthenticatedClientAsync("shopping-api");

		var response = await client.PutAsJsonAsync(CheckEndpoint, new { name = string.Empty, isChecked = true });

		response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
	}

	[Fact]
	public async Task GetShoppingMode_AfterStartAndAddingAnItem_ReportsActiveWithOnePendingChange()
	{
		using var client = await fixture.CreateAuthenticatedClientAsync("shopping-api");
		await client.PostAsync($"{ShoppingModeEndpoint}/start", content: null);
		await AddItemAsync(client, "Kerbel", 1m, "Bund");

		var mode = await client.GetFromJsonAsync<JsonElement>(ShoppingModeEndpoint, JsonOptions);

		mode.GetProperty("pendingChangesCount").GetInt32().Should().Be(1);
	}

	[Fact]
	public async Task GetShoppingMode_WithoutAuth_Returns401()
	{
		var response = await fixture.ShoppingApi.GetAsync(ShoppingModeEndpoint);

		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	private static async Task AddItemAsync(HttpClient client, string name, decimal quantity, string unit)
	{
		var response = await client.PostAsJsonAsync(ItemsEndpoint, new { name, quantity, unit });
		response.StatusCode.Should().Be(HttpStatusCode.Created);
	}

	// Null while the projection has not picked the item up yet, so a missing item fails the assertion.
	private static async Task<bool?> IsBoughtAsync(HttpClient client, string name) =>
		(await FindAsync(client, name))?.GetProperty("isBought").GetBoolean();

	private static async Task<JsonElement?> FindAsync(HttpClient client, string name)
	{
		var merged = await client.GetFromJsonAsync<JsonElement>(MergedEndpoint, JsonOptions);
		foreach (var item in merged.GetProperty("items").EnumerateArray())
		{
			if (item.GetProperty("itemName").GetString() == name) return item;
		}

		return null;
	}
}
