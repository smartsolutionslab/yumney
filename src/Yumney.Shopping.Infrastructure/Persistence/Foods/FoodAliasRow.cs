namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Foods;

/// <summary>
/// One name the model has identified, e.g. "rispentomaten" → <c>vine-tomato</c>.
/// Shared by all users: what a name means does not depend on who wrote it.
/// </summary>
public sealed class FoodAliasRow
{
	public string Alias { get; set; } = default!;

	public string FoodKey { get; set; } = default!;

	public string GermanName { get; set; } = default!;

	public string EnglishName { get; set; } = default!;

	public string? Category { get; set; }

	public DateTime LearnedAt { get; set; }
}
