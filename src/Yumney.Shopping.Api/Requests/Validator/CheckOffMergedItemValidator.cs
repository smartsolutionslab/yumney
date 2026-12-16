using FluentValidation;

namespace SmartSolutionsLab.Yumney.Shopping.Api.Requests.Validator;

public sealed class CheckOffMergedItemValidator : AbstractValidator<CheckOffMergedItem>
{
	public CheckOffMergedItemValidator()
	{
		RuleFor(request => request.Name).NotEmpty().WithMessage("Item name is required.");
	}
}
