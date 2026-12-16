using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shared.Web;
using SmartSolutionsLab.Yumney.Shopping.Application.Commands;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries;

namespace SmartSolutionsLab.Yumney.Shopping.Api;

/// <content>
/// Working through the merged list in the shop: tick items off and read the shopping-mode state.
/// </content>
public static partial class ShoppingEndpoints
{
	private static void MapPurchaseEndpoints(RouteGroupBuilder group)
	{
		group.MapPut("/items/check", CheckOffMergedItem)
			.WithName("CheckOffMergedItem")
			.WithTags("Shopping")
			.WithValidation<Requests.CheckOffMergedItem>()
			.Produces(StatusCodes.Status204NoContent)
			.ProducesValidationProblem();

		static async Task<IResult> CheckOffMergedItem(
			Requests.CheckOffMergedItem request,
			ICommandHandler<CheckOffMergedItemCommand, Result> handler,
			CancellationToken cancellationToken)
		{
			var (itemName, unit, isChecked) = request.ToValueObjects();
			var command = new CheckOffMergedItemCommand(itemName, unit, isChecked);

			var result = await handler.HandleAsync(command, cancellationToken);
			return result.ToNoContent();
		}

		group.MapGet("/shopping-mode", GetShoppingMode)
			.WithName("GetShoppingMode")
			.WithTags("Shopping")
			.Produces<ShoppingModeDto>();

		static async Task<IResult> GetShoppingMode(
			IQueryHandler<GetShoppingModeQuery, Result<ShoppingModeDto>> handler,
			CancellationToken cancellationToken)
		{
			var result = await handler.HandleAsync(new GetShoppingModeQuery(), cancellationToken);
			return result.ToOk();
		}
	}
}
