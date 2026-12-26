using FluentValidation;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests.Validator;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Tests.Requests;

public class UpdateRecipeValidatorTests : RecipeContentValidatorTests<UpdateRecipe>
{
	protected override IValidator<UpdateRecipe> Validator { get; } = new UpdateRecipeValidator();

	protected override UpdateRecipe CreateRequest(RecipeContent content) =>
		new(
			content.Title,
			content.Description,
			content.Ingredients,
			content.Steps,
			content.Servings,
			content.PrepTimeMinutes,
			content.CookTimeMinutes,
			content.Difficulty,
			content.ImageUrl);
}
