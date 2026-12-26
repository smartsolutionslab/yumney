using FluentValidation;
using FluentValidation.TestHelper;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests.Validator;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Tests.Requests;

public class SaveRecipeValidatorTests : RecipeContentValidatorTests<SaveRecipe>
{
	protected override IValidator<SaveRecipe> Validator { get; } = new SaveRecipeValidator();

	[Fact]
	public void Validate_NullSourceUrl_HasNoError()
	{
		var recipe = CreateRequest(ValidContent) with { SourceUrl = null };

		var result = Validator.TestValidate(recipe);

		result.ShouldNotHaveValidationErrorFor(request => request.SourceUrl);
	}

	[Fact]
	public void Validate_EmptySourceUrl_HasNoError()
	{
		var recipe = CreateRequest(ValidContent) with { SourceUrl = string.Empty };

		var result = Validator.TestValidate(recipe);

		result.ShouldNotHaveValidationErrorFor(request => request.SourceUrl);
	}

	[Fact]
	public void Validate_ValidRequestWithNullSourceUrl_HasNoErrors()
	{
		var recipe = CreateRequest(ValidContent) with { SourceUrl = null };

		var result = Validator.TestValidate(recipe);

		result.ShouldNotHaveAnyValidationErrors();
	}

	[Theory]
	[InlineData("not-a-url")]
	[InlineData("ftp://example.com")]
	public void Validate_InvalidSourceUrl_HasError(string sourceUrl)
	{
		var recipe = CreateRequest(ValidContent) with { SourceUrl = sourceUrl };

		var result = Validator.TestValidate(recipe);

		result.ShouldHaveValidationErrorFor(request => request.SourceUrl);
	}

	[Fact]
	public void Validate_ValidHttpUrl_HasNoError()
	{
		var recipe = CreateRequest(ValidContent) with { SourceUrl = "http://example.com/recipe" };

		var result = Validator.TestValidate(recipe);

		result.ShouldNotHaveValidationErrorFor(request => request.SourceUrl);
	}

	[Fact]
	public void Validate_ValidHttpsUrl_HasNoError()
	{
		var recipe = CreateRequest(ValidContent) with { SourceUrl = "https://example.com/recipe" };

		var result = Validator.TestValidate(recipe);

		result.ShouldNotHaveValidationErrorFor(request => request.SourceUrl);
	}

	[Fact]
	public void Validate_SourceUrlExceedsMaxLength_HasError()
	{
		var recipe = CreateRequest(ValidContent) with
		{
			SourceUrl = "https://example.com/" + new string('a', 2040),
		};

		var result = Validator.TestValidate(recipe);

		result.ShouldHaveValidationErrorFor(request => request.SourceUrl);
	}

	protected override SaveRecipe CreateRequest(RecipeContent content) =>
		new(
			content.Title,
			content.Description,
			content.Ingredients,
			content.Steps,
			content.Servings,
			content.PrepTimeMinutes,
			content.CookTimeMinutes,
			content.Difficulty,
			content.ImageUrl,
			SourceUrl: "https://example.com/recipe");
}
