using FluentAssertions;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests;
using SmartSolutionsLab.Yumney.Recipes.Api.Requests.Validator;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Tests.Requests.Validator;

public class UpdateRecipeNotesValidatorTests
{
	private readonly UpdateRecipeNotesValidator validator = new();

	[Fact]
	public void Validate_NoNotes_IsValid()
	{
		var result = validator.Validate(new UpdateRecipeNotes(null));

		result.IsValid.Should().BeTrue();
	}

	[Fact]
	public void Validate_NotesAtMaxLength_IsValid()
	{
		var result = validator.Validate(new UpdateRecipeNotes(new string('a', Notes.MaxLength)));

		result.IsValid.Should().BeTrue();
	}

	[Fact]
	public void Validate_NotesExceedMaxLength_IsNotValid()
	{
		var result = validator.Validate(new UpdateRecipeNotes(new string('a', Notes.MaxLength + 1)));

		result.Errors.Should().ContainSingle().Which.PropertyName.Should().Be("Notes");
	}
}
