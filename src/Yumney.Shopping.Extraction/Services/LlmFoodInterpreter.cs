using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmartSolutionsLab.Yumney.Shared.AI;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Extraction.Services;

#pragma warning disable SA1601
public sealed partial class LlmFoodInterpreter(
	[FromKeyedServices(LlmTasks.Fast)] IChatClient chatClient,
	ILogger<LlmFoodInterpreter> logger)
	: IFoodInterpreter
{
#pragma warning disable SA1303
	private const string systemPrompt = """
		You identify grocery items. For each line in <items> name the generic food or product it refers to.
		The items are written in English or German.

		Respond with JSON: one entry per input item with
		- "name": the input line copied verbatim
		- "key": the generic item in English, singular, lower-case, words joined by hyphens
		- "german": what a German shopper writes on a shopping list (plural where that is usual)
		- "english": the same in English

		Rules:
		- The same item always gets the same key, whatever the language or spelling.
		- Ignore quantities, packaging, preparation and quality words (fresh, chopped, organic, frisch, gehackt, Bio).
		- Keep genuinely different products apart: a red onion is not an onion, smoked salmon is not salmon.
		- Household items get a key too.

		Examples:
		"Rispentomaten" → key "vine-tomato", german "Rispentomaten", english "vine tomatoes"
		"frische gehackte Petersilie" → key "parsley", german "Petersilie", english "parsley"
		"oat milk" → key "oat-milk", german "Haferdrink", english "oat milk"
		"Räucherlachs" → key "smoked-salmon", german "Räucherlachs", english "smoked salmon"
		"Spülschwamm" → key "dish-sponge", german "Spülschwämme", english "dish sponges"
		""";
#pragma warning restore SA1303

	// One request for the whole list; whatever the model skips or garbles
	// stays unidentified and is asked again the next time it turns up.
	public async Task<IReadOnlyDictionary<ItemName, ResolvedFood>> InterpretAsync(
		IReadOnlyCollection<ItemName> names,
		CancellationToken cancellationToken = default)
	{
		Dictionary<ItemName, ResolvedFood> foods = [];
		if (names.Count == 0) return foods;

		List<ChatMessage> messages =
		[
			new(ChatRole.System, systemPrompt),
			new(ChatRole.User, $"<items>\n{string.Join('\n', names.Select(name => name.Value))}\n</items>"),
		];

		try
		{
			var response = await chatClient.GetResponseAsync(messages, LlmJson.OptionsFor<InterpretationResponse>(), cancellationToken);
			var interpreted = ToFoods(LlmJson.Deserialize<InterpretationResponse>(response.Text)?.Items ?? []);
			foreach (var name in names)
			{
				if (interpreted.TryGetValue(name.Value, out var food)) foods[name] = food;
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex)
		{
			LogInterpretationFailed(names.Count, ex.Message);
		}

		return foods;
	}

	private Dictionary<string, ResolvedFood> ToFoods(IReadOnlyList<InterpretedItem> items)
	{
		Dictionary<string, ResolvedFood> foods = new(StringComparer.OrdinalIgnoreCase);
		foreach (var (name, key, german, english) in items)
		{
			if (string.IsNullOrWhiteSpace(name)) continue;

			var normalizedKey = key?.Trim().ToLowerInvariant() ?? string.Empty;
			if (!KeyShape().IsMatch(normalizedKey) || !IsUsableName(german) || !IsUsableName(english))
			{
				LogUnusableAnswer(name, key ?? string.Empty);
				continue;
			}

			foods.TryAdd(name.Trim(), new ResolvedFood(FoodKey.From(normalizedKey), FoodNames.Of(german!, english!), null));
		}

		return foods;
	}

#pragma warning disable SA1204
	private static bool IsUsableName(string? name) => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= FoodName.MaxLength;
#pragma warning restore SA1204

	[GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$")]
	private static partial Regex KeyShape();

	[LoggerMessage(Level = LogLevel.Warning, Message = "LLM food interpretation failed for {ItemCount} item(s): {Reason}")]
	private partial void LogInterpretationFailed(int itemCount, string reason);

	[LoggerMessage(Level = LogLevel.Warning, Message = "LLM returned an unusable food for '{ItemName}': key '{Key}'")]
	private partial void LogUnusableAnswer(string itemName, string key);

#pragma warning disable SA1201, SA1202
	internal sealed record InterpretationResponse(IReadOnlyList<InterpretedItem>? Items);

	internal sealed record InterpretedItem(string? Name, string? Key, string? German, string? English);
#pragma warning restore SA1201, SA1202
}
