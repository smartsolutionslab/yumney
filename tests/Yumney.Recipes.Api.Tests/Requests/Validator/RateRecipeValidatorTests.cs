using FluentAssertions;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests.Validator;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Tests.Requests.Validator;

public class RateRecipeValidatorTests
{
	private readonly RateRecipeValidator validator = new();

	[Theory]
	[InlineData(Rating.MinValue)]
	[InlineData(Rating.MaxValue)]
	public void Validate_RatingAtTheLimits_IsValid(int rating)
	{
		var result = validator.Validate(new RateRecipe(rating));

		result.IsValid.Should().BeTrue();
	}

	[Theory]
	[InlineData(Rating.MinValue - 1)]
	[InlineData(Rating.MaxValue + 1)]
	public void Validate_RatingBeyondTheLimits_NamesTheAllowedRange(int rating)
	{
		var result = validator.Validate(new RateRecipe(rating));

		result.Errors.Should().ContainSingle()
			.Which.ErrorMessage.Should().Be($"Rating must be between {Rating.MinValue} and {Rating.MaxValue}.");
	}
}
