using FluentAssertions;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Api.Tests.Requests;

public class CheckOffMergedItemValidatorTests
{
	private readonly Api.Requests.Validator.CheckOffMergedItemValidator validator = new();

	[Fact]
	public void Validate_NameWithoutUnit_IsValid()
	{
		var request = new Api.Requests.CheckOffMergedItem("Eggs", null, IsChecked: true);

		var result = validator.Validate(request);

		result.IsValid.Should().BeTrue();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void Validate_EmptyName_IsInvalid(string? name)
	{
		var request = new Api.Requests.CheckOffMergedItem(name!, "L", IsChecked: true);

		var result = validator.Validate(request);

		result.IsValid.Should().BeFalse();
	}
}
