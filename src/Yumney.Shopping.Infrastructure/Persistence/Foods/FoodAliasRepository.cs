using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Quantities.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Foods;

public sealed class FoodAliasRepository(ShoppingDbContext context, TimeProvider timeProvider) : IFoodAliasRepository
{
	public async Task<IReadOnlyDictionary<ItemName, ResolvedFood>> FindManyAsync(
		IReadOnlyCollection<ItemName> names,
		CancellationToken cancellationToken = default)
	{
		List<string> aliases = [.. names.Select(AliasOf).Distinct()];

		var rows = await context.FoodAliases
			.AsNoTracking()
			.Where(row => aliases.Contains(row.Alias))
			.ToDictionaryAsync(row => row.Alias, cancellationToken);

		Dictionary<ItemName, ResolvedFood> foods = [];
		foreach (var name in names)
		{
			if (rows.TryGetValue(AliasOf(name), out var row)) foods[name] = row.ToResolvedFood();
		}

		return foods;
	}

	// Two requests can learn the same name at once, and this may run inside a
	// projection's transaction, where a unique-key violation would abort the
	// whole transaction. ON CONFLICT keeps the first answer and never fails.
	public async Task RememberAsync(
		IReadOnlyDictionary<ItemName, ResolvedFood> foods,
		CancellationToken cancellationToken = default)
	{
		var learnedAt = timeProvider.GetUtcNow().UtcDateTime;
		foreach (var (name, food) in foods)
		{
			if (food.Names is null) continue;

			var alias = AliasOf(name);
			var (key, german, english) = (food.Key.Value, food.Names.German.Value, food.Names.English.Value);
			var category = food.Category?.Value;
			await context.Database.ExecuteSqlAsync(
				$"""
				INSERT INTO "FoodAliases" ("Alias", "FoodKey", "GermanName", "EnglishName", "Category", "LearnedAt")
				VALUES ({alias}, {key}, {german}, {english}, {category}, {learnedAt})
				ON CONFLICT ("Alias") DO NOTHING
				""",
				cancellationToken);
		}
	}

	private static string AliasOf(ItemName name) => FoodKey.NormalizeName(name.Value);
}
