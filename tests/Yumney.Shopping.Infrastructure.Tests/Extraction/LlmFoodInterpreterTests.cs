using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;
using SmartSolutionsLab.Yumney.Shopping.Extraction.Services;
using SmartSolutionsLab.Yumney.TestBuilders.Llm;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Tests.Extraction;

public class LlmFoodInterpreterTests
{
	private static readonly ItemName VineTomatoes = ItemName.From("Rispentomaten");
	private static readonly ItemName OatMilk = ItemName.From("oat milk");

	[Fact]
	public async Task InterpretAsync_SeveralItems_AsksLlmOnce()
	{
		var chatClient = new ScriptedChatClient(Reply(
			("Rispentomaten", "vine-tomato", "Rispentomaten", "vine tomatoes"),
			("oat milk", "oat-milk", "Haferdrink", "oat milk")));

		await Interpreter(chatClient).InterpretAsync([VineTomatoes, OatMilk]);

		chatClient.InvocationCount.Should().Be(1);
	}

	[Fact]
	public async Task InterpretAsync_IdentifiedItem_ReturnsKeyAndNames()
	{
		var chatClient = new ScriptedChatClient(Reply(("Rispentomaten", "vine-tomato", "Rispentomaten", "vine tomatoes")));

		var foods = await Interpreter(chatClient).InterpretAsync([VineTomatoes]);

		foods[VineTomatoes].Should().Be(
			new ResolvedFood(FoodKey.From("vine-tomato"), FoodNames.Of("Rispentomaten", "vine tomatoes"), null));
	}

	[Fact]
	public async Task InterpretAsync_ReplyNameInDifferentCase_StillMatchesTheItem()
	{
		var chatClient = new ScriptedChatClient(Reply(("RISPENTOMATEN", "vine-tomato", "Rispentomaten", "vine tomatoes")));

		var foods = await Interpreter(chatClient).InterpretAsync([VineTomatoes]);

		foods.Should().ContainKey(VineTomatoes);
	}

	[Fact]
	public async Task InterpretAsync_ItemMissingFromReply_IsLeftOut()
	{
		var chatClient = new ScriptedChatClient(Reply(("Rispentomaten", "vine-tomato", "Rispentomaten", "vine tomatoes")));

		var foods = await Interpreter(chatClient).InterpretAsync([VineTomatoes, OatMilk]);

		foods.Should().NotContainKey(OatMilk);
	}

	[Theory]
	[InlineData("Vine Tomato")]
	[InlineData("vine_tomato")]
	[InlineData("-tomato")]
	[InlineData("")]
	public async Task InterpretAsync_KeyNotInKeyShape_IsLeftOut(string key)
	{
		var chatClient = new ScriptedChatClient(Reply(("Rispentomaten", key, "Rispentomaten", "vine tomatoes")));

		var foods = await Interpreter(chatClient).InterpretAsync([VineTomatoes]);

		foods.Should().BeEmpty();
	}

	[Fact]
	public async Task InterpretAsync_MissingTranslation_IsLeftOut()
	{
		var chatClient = new ScriptedChatClient(Reply(("Rispentomaten", "vine-tomato", string.Empty, "vine tomatoes")));

		var foods = await Interpreter(chatClient).InterpretAsync([VineTomatoes]);

		foods.Should().BeEmpty();
	}

	[Fact]
	public async Task InterpretAsync_LlmUnavailable_ReturnsNothingInsteadOfThrowing()
	{
		var chatClient = new ScriptedChatClient(new HttpRequestException("upstream down"));

		var foods = await Interpreter(chatClient).InterpretAsync([VineTomatoes]);

		foods.Should().BeEmpty();
	}

	[Fact]
	public async Task InterpretAsync_NoItems_SkipsLlm()
	{
		var chatClient = new ScriptedChatClient(Reply());

		await Interpreter(chatClient).InterpretAsync([]);

		chatClient.InvocationCount.Should().Be(0);
	}

	[Fact]
	public async Task InterpretAsync_SendsEveryItemOnItsOwnLine()
	{
		var chatClient = new ScriptedChatClient(Reply());

		await Interpreter(chatClient).InterpretAsync([VineTomatoes, OatMilk]);

		chatClient.LastUserText.Should().Contain("Rispentomaten\noat milk");
	}

	private static LlmFoodInterpreter Interpreter(ScriptedChatClient chatClient) =>
		new(chatClient, NullLogger<LlmFoodInterpreter>.Instance);

	private static string Reply(params (string Name, string Key, string German, string English)[] items) =>
		$$"""{"items":[{{string.Join(",", items.Select(item =>
			$$"""{"name":"{{item.Name}}","key":"{{item.Key}}","german":"{{item.German}}","english":"{{item.English}}"}"""))}}]}""";
}
