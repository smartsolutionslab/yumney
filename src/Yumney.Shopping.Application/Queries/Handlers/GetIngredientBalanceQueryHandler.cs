using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shared.Quantities;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Queries.Handlers;

/// <summary>
/// The pantry: tracked stock plus the user's staples. Entries are matched by
/// food rather than by name, so a tracked "Tomaten" hides the staple
/// "tomatoes", and every entry carries its name in each UI language where
/// the food is known.
/// </summary>
/// <param name="readModel">Read model of the tracked stock.</param>
/// <param name="staplesProvider">The user's staples.</param>
/// <param name="foods">Resolves item names to language-independent foods.</param>
/// <param name="currentUser">The signed-in user the request runs for.</param>
public sealed class GetIngredientBalanceQueryHandler(
	IIngredientBalanceReadModelRepository readModel,
	IStaplesProvider staplesProvider,
	IFoodResolver foods,
	ICurrentUser currentUser)
	: IQueryHandler<GetIngredientBalanceQuery, Result<IngredientBalanceDto>>
{
	public async Task<Result<IngredientBalanceDto>> HandleAsync(GetIngredientBalanceQuery query, CancellationToken cancellationToken = default)
	{
		var owner = currentUser.AsOwner();

		var atHomeTask = readModel.GetAtHomeItemsAsync(owner, cancellationToken);
		var staplesTask = staplesProvider.GetStapleNamesAsync(cancellationToken);
		await Task.WhenAll(atHomeTask, staplesTask);

		var atHomeItems = await atHomeTask;
		List<string> staples = [.. (await staplesTask).Where(staple => !string.IsNullOrWhiteSpace(staple))];

		List<ItemName> names = [.. atHomeItems.Select(item => ItemName.From(item.ItemName)), .. staples.Select(ItemName.From)];
		var resolved = await foods.ResolveManyAsync(names, cancellationToken);

		HashSet<FoodKey> listed = [];
		List<IngredientBalanceItemDto> items = [];
		foreach (var item in atHomeItems)
		{
			var food = resolved[ItemName.From(item.ItemName)];
			listed.Add(food.Key);
			items.Add(item.Named(food.Names));
		}

		items.AddRange(StaplesNotYetListed(staples, resolved, listed));

		List<IngredientBalanceItemDto> sorted = [
			.. items
				.OrderBy(item => IngredientCategory.From(item.Category).DisplayOrder)
				.ThenBy(item => item.ItemName, StringComparer.OrdinalIgnoreCase),
		];

		return sorted.ToBalanceDto();
	}

	private static IEnumerable<IngredientBalanceItemDto> StaplesNotYetListed(
		List<string> staples,
		IReadOnlyDictionary<ItemName, ResolvedFood> resolved,
		HashSet<FoodKey> listed)
	{
		foreach (var staple in staples.OrderBy(staple => staple, StringComparer.OrdinalIgnoreCase))
		{
			var food = resolved[ItemName.From(staple)];
			if (!listed.Add(food.Key)) continue;

			var category = food.Category ?? IngredientCategoryResolver.Resolve(staple) ?? IngredientCategory.Other;
			yield return category.ToStapleBalanceItem(staple, food.Names);
		}
	}
}
