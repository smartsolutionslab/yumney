using FluentValidation;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Requests.Validator;

/// <summary>
/// Rules for the recipe fields that saving and updating have in common.
/// </summary>
/// <typeparam name="TRequest">The request that carries the fields.</typeparam>
public abstract class RecipeContentValidator<TRequest> : AbstractValidator<TRequest>
	where TRequest : IRecipeContent
{
	protected RecipeContentValidator()
	{
		RuleFor(request => request.Title)
			.NotEmpty()
			.MaximumLength(RecipeTitle.MaxLength);

		ConfigureOptionalFieldRules();

		RuleFor(request => request.Ingredients)
			.NotEmpty()
			.WithMessage("At least one ingredient is required.");
		RuleForEach(request => request.Ingredients).SetValidator(new SaveRecipeIngredientValidator());

		RuleFor(request => request.Steps)
			.NotEmpty()
			.WithMessage("At least one step is required.");
		RuleForEach(request => request.Steps).SetValidator(new SaveRecipeStepValidator());
	}

	private void ConfigureOptionalFieldRules()
	{
		RuleFor(request => request.Description)
			.MaximumLength(RecipeDescription.MaxLength)
			.When(request => request.Description is not null);

		RuleFor(request => request.ImageUrl!)
			.MustBeValidHttpUrl(ImageUrl.MaxLength)
			.When(request => request.ImageUrl.HasValue());

		RuleFor(request => request.Difficulty)
			.NotEmpty()
			.MaximumLength(Difficulty.MaxLength)
			.When(request => request.Difficulty is not null);

		RuleFor(request => request.Servings)
			.GreaterThan(0)
			.When(request => request.Servings.HasValue);

		RuleFor(request => request.PrepTimeMinutes)
			.GreaterThanOrEqualTo(0)
			.When(request => request.PrepTimeMinutes.HasValue);

		RuleFor(request => request.CookTimeMinutes)
			.GreaterThanOrEqualTo(0)
			.When(request => request.CookTimeMinutes.HasValue);
	}
}
