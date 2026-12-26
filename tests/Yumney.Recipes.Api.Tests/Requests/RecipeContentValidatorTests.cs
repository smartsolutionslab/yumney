using FluentAssertions;
using FluentValidation;
using FluentValidation.TestHelper;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Tests.Requests;

/// <summary>
/// Tests for the rules that saving and updating a recipe have in common. They run once per request type.
/// </summary>
/// <typeparam name="TRequest">The request under test.</typeparam>
public abstract class RecipeContentValidatorTests<TRequest>
	where TRequest : IRecipeContent
{
	protected static RecipeContent ValidContent { get; } = new(
		"Pasta Carbonara",
		"A classic dish",
		[new SaveRecipeIngredient("Spaghetti", 400, "g")],
		[new SaveRecipeStep(1, "Cook pasta")],
		4,
		10,
		20,
		"medium",
		null);

	protected abstract IValidator<TRequest> Validator { get; }

	[Fact]
	public void Validate_ValidRequest_HasNoErrors()
	{
		var result = Validate(ValidContent);

		result.ShouldNotHaveAnyValidationErrors();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public void Validate_EmptyTitle_HasError(string? title)
	{
		var result = Validate(ValidContent with { Title = title! });

		result.ShouldHaveValidationErrorFor(request => request.Title);
	}

	[Fact]
	public void Validate_TitleExceedsMaxLength_HasError()
	{
		var result = Validate(ValidContent with { Title = new string('a', 201) });

		result.ShouldHaveValidationErrorFor(request => request.Title);
	}

	[Fact]
	public void Validate_TitleAtMaxLength_HasNoError()
	{
		var result = Validate(ValidContent with { Title = new string('a', 200) });

		result.ShouldNotHaveValidationErrorFor(request => request.Title);
	}

	[Fact]
	public void Validate_EmptyIngredients_HasError()
	{
		var result = Validate(ValidContent with { Ingredients = [] });

		result.ShouldHaveValidationErrorFor(request => request.Ingredients);
	}

	[Fact]
	public void Validate_IngredientWithEmptyName_HasError()
	{
		var result = Validate(ValidContent with { Ingredients = [new SaveRecipeIngredient(string.Empty, null, null)] });

		result.IsValid.Should().BeFalse();
	}

	[Fact]
	public void Validate_EmptySteps_HasError()
	{
		var result = Validate(ValidContent with { Steps = [] });

		result.ShouldHaveValidationErrorFor(request => request.Steps);
	}

	[Fact]
	public void Validate_StepWithEmptyDescription_HasError()
	{
		var result = Validate(ValidContent with { Steps = [new SaveRecipeStep(1, string.Empty)] });

		result.IsValid.Should().BeFalse();
	}

	[Fact]
	public void Validate_NullOptionalFields_HasNoErrors()
	{
		var content = ValidContent with
		{
			Description = null,
			Servings = null,
			PrepTimeMinutes = null,
			CookTimeMinutes = null,
			Difficulty = null,
			ImageUrl = null,
		};

		var result = Validate(content);

		result.ShouldNotHaveAnyValidationErrors();
	}

	[Fact]
	public void Validate_ZeroServings_HasError()
	{
		var result = Validate(ValidContent with { Servings = 0 });

		result.ShouldHaveValidationErrorFor(request => request.Servings);
	}

	[Fact]
	public void Validate_NegativeServings_HasError()
	{
		var result = Validate(ValidContent with { Servings = -1 });

		result.ShouldHaveValidationErrorFor(request => request.Servings);
	}

	[Fact]
	public void Validate_PositiveServings_HasNoError()
	{
		var result = Validate(ValidContent with { Servings = 1 });

		result.ShouldNotHaveValidationErrorFor(request => request.Servings);
	}

	[Fact]
	public void Validate_NegativePrepTime_HasError()
	{
		var result = Validate(ValidContent with { PrepTimeMinutes = -1 });

		result.ShouldHaveValidationErrorFor(request => request.PrepTimeMinutes);
	}

	[Fact]
	public void Validate_ZeroPrepTime_HasNoError()
	{
		var result = Validate(ValidContent with { PrepTimeMinutes = 0 });

		result.ShouldNotHaveValidationErrorFor(request => request.PrepTimeMinutes);
	}

	[Fact]
	public void Validate_NegativeCookTime_HasError()
	{
		var result = Validate(ValidContent with { CookTimeMinutes = -1 });

		result.ShouldHaveValidationErrorFor(request => request.CookTimeMinutes);
	}

	[Fact]
	public void Validate_ZeroCookTime_HasNoError()
	{
		var result = Validate(ValidContent with { CookTimeMinutes = 0 });

		result.ShouldNotHaveValidationErrorFor(request => request.CookTimeMinutes);
	}

	[Fact]
	public void Validate_DescriptionExceedsMaxLength_HasError()
	{
		var result = Validate(ValidContent with { Description = new string('a', 2001) });

		result.ShouldHaveValidationErrorFor(request => request.Description);
	}

	[Fact]
	public void Validate_DescriptionAtMaxLength_HasNoError()
	{
		var result = Validate(ValidContent with { Description = new string('a', 2000) });

		result.ShouldNotHaveValidationErrorFor(request => request.Description);
	}

	[Fact]
	public void Validate_DifficultyExceedsMaxLength_HasError()
	{
		var result = Validate(ValidContent with { Difficulty = new string('a', 51) });

		result.ShouldHaveValidationErrorFor(request => request.Difficulty);
	}

	[Fact]
	public void Validate_EmptyDifficulty_HasError()
	{
		var result = Validate(ValidContent with { Difficulty = string.Empty });

		result.ShouldHaveValidationErrorFor(request => request.Difficulty);
	}

	[Fact]
	public void Validate_InvalidImageUrl_HasError()
	{
		var result = Validate(ValidContent with { ImageUrl = "not-a-url" });

		result.ShouldHaveValidationErrorFor(request => request.ImageUrl);
	}

	[Fact]
	public void Validate_ValidImageUrl_HasNoError()
	{
		var result = Validate(ValidContent with { ImageUrl = "https://example.com/image.jpg" });

		result.ShouldNotHaveValidationErrorFor(request => request.ImageUrl);
	}

	[Fact]
	public void Validate_ImageUrlExceedsMaxLength_HasError()
	{
		var result = Validate(ValidContent with { ImageUrl = "https://example.com/" + new string('a', 2040) });

		result.ShouldHaveValidationErrorFor(request => request.ImageUrl);
	}

	[Fact]
	public void Validate_IngredientNameExceedsMaxLength_HasError()
	{
		var result = Validate(ValidContent with { Ingredients = [new SaveRecipeIngredient(new string('a', 201), null, null)] });

		result.IsValid.Should().BeFalse();
	}

	[Fact]
	public void Validate_NegativeIngredientAmount_HasError()
	{
		var result = Validate(ValidContent with { Ingredients = [new SaveRecipeIngredient("Flour", -1, "g")] });

		result.IsValid.Should().BeFalse();
	}

	[Fact]
	public void Validate_ZeroIngredientAmount_HasNoError()
	{
		var result = Validate(ValidContent with { Ingredients = [new SaveRecipeIngredient("Flour", 0, "g")] });

		result.ShouldNotHaveAnyValidationErrors();
	}

	[Fact]
	public void Validate_IngredientWithNullAmountAndUnit_HasNoError()
	{
		var result = Validate(ValidContent with { Ingredients = [new SaveRecipeIngredient("Salt", null, null)] });

		result.ShouldNotHaveAnyValidationErrors();
	}

	[Fact]
	public void Validate_IngredientUnitExceedsMaxLength_HasError()
	{
		var result = Validate(ValidContent with { Ingredients = [new SaveRecipeIngredient("Flour", 500, new string('a', 51))] });

		result.IsValid.Should().BeFalse();
	}

	[Fact]
	public void Validate_StepDescriptionExceedsMaxLength_HasError()
	{
		var result = Validate(ValidContent with { Steps = [new SaveRecipeStep(1, new string('a', 2001))] });

		result.IsValid.Should().BeFalse();
	}

	[Fact]
	public void Validate_ZeroStepNumber_HasError()
	{
		var result = Validate(ValidContent with { Steps = [new SaveRecipeStep(0, "Cook pasta")] });

		result.IsValid.Should().BeFalse();
	}

	[Fact]
	public void Validate_NegativeStepNumber_HasError()
	{
		var result = Validate(ValidContent with { Steps = [new SaveRecipeStep(-1, "Cook pasta")] });

		result.IsValid.Should().BeFalse();
	}

	protected abstract TRequest CreateRequest(RecipeContent content);

	private TestValidationResult<TRequest> Validate(RecipeContent content) => Validator.TestValidate(CreateRequest(content));
}
