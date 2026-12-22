using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Materialized read model for a single meal plan slot.
/// One row per (OwnerId, Week, Day, MealType).
/// </summary>
public sealed class MealPlanSlotReadItem
{
	public Guid Id { get; set; }

	public string OwnerId { get; set; } = default!;

	public string Week { get; set; } = default!;

	public string Day { get; set; } = default!;

	public string MealType { get; set; } = default!;

	public string ContentType { get; set; } = default!;

	public Guid? RecipeIdentifier { get; set; }

	public string? RecipeTitle { get; set; }

	public int Servings { get; set; }

	public string? FreetextLabel { get; set; }

	public string? LeftoverLabel { get; set; }

	public string? LeftoverSourceDay { get; set; }

	public string? LeftoverSourceMealType { get; set; }

	public string State { get; set; } = default!;

	public DateTime LastUpdated { get; set; }

	// Content columns are mutually exclusive: each transition clears the
	// columns of the other content kinds, mirroring MealSlot.WithRecipe & co.
	internal void ShowRecipe(Guid recipeIdentifier, string recipeTitle)
	{
		ClearContent();
		ContentType = nameof(SlotContentType.Recipe);
		RecipeIdentifier = recipeIdentifier;
		RecipeTitle = recipeTitle;
	}

	internal void ShowFreetext(string label)
	{
		ClearContent();
		ContentType = nameof(SlotContentType.Freetext);
		FreetextLabel = label;
	}

	internal void ShowLeftover(string label, DayOfWeek sourceDay, MealType sourceMealType)
	{
		ClearContent();
		ContentType = nameof(SlotContentType.Leftover);
		LeftoverLabel = label;
		LeftoverSourceDay = sourceDay.ToString();
		LeftoverSourceMealType = sourceMealType.ToString();
	}

	internal void ClearContent()
	{
		ContentType = nameof(SlotContentType.Empty);
		RecipeIdentifier = null;
		RecipeTitle = null;
		FreetextLabel = null;
		LeftoverLabel = null;
		LeftoverSourceDay = null;
		LeftoverSourceMealType = null;
	}

	internal void SwapContentWith(MealPlanSlotReadItem other)
	{
		(ContentType, other.ContentType) = (other.ContentType, ContentType);
		(RecipeIdentifier, other.RecipeIdentifier) = (other.RecipeIdentifier, RecipeIdentifier);
		(RecipeTitle, other.RecipeTitle) = (other.RecipeTitle, RecipeTitle);
		(Servings, other.Servings) = (other.Servings, Servings);
		(FreetextLabel, other.FreetextLabel) = (other.FreetextLabel, FreetextLabel);
		(LeftoverLabel, other.LeftoverLabel) = (other.LeftoverLabel, LeftoverLabel);
		(LeftoverSourceDay, other.LeftoverSourceDay) = (other.LeftoverSourceDay, LeftoverSourceDay);
		(LeftoverSourceMealType, other.LeftoverSourceMealType) = (other.LeftoverSourceMealType, LeftoverSourceMealType);
		(State, other.State) = (other.State, State);
	}
}
