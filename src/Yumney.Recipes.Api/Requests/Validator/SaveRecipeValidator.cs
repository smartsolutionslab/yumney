using FluentValidation;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Requests.Validator;

public sealed class SaveRecipeValidator : RecipeContentValidator<SaveRecipe>
{
	public SaveRecipeValidator()
	{
		RuleFor(request => request.SourceUrl!)
			.MustBeValidHttpUrl(RecipeUrl.MaxLength)
			.When(request => request.SourceUrl.HasValue());
	}
}
