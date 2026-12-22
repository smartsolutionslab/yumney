using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shared.Web;
using SmartSolutionsLab.Yumney.Shopping.Application.Commands;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries;

namespace SmartSolutionsLab.Yumney.Shopping.Api;

/// <content>
/// Working through the merged list in the shop: start and end shopping mode, tick items off and read the shopping-mode state.
/// </content>
public static partial class ShoppingEndpoints
{
	private static void MapPurchaseEndpoints(RouteGroupBuilder group)
	{
		group.MapPut("/items/check", CheckOffMergedItem)
			.WithName("CheckOffMergedItem")
			.WithValidation<Requests.CheckOffMergedItem>()
			.Produces(StatusCodes.Status204NoContent)
			.ProducesValidationProblem();

		group.MapGet("/shopping-mode", GetShoppingMode)
			.WithName("GetShoppingMode")
			.Produces<ShoppingModeDto>();

		group.MapPost("/shopping-mode/start", StartShoppingMode)
			.WithName("StartShoppingMode")
			.Produces(StatusCodes.Status204NoContent);

		group.MapPost("/shopping-mode/end", EndShoppingMode)
			.WithName("EndShoppingMode")
			.Produces(StatusCodes.Status204NoContent);
	}

	private static async Task<IResult> CheckOffMergedItem(
		Requests.CheckOffMergedItem request,
		ICommandHandler<CheckOffMergedItemCommand, Result> handler,
		CancellationToken cancellationToken)
	{
		var (itemName, unit, isChecked) = request.ToValueObjects();
		var command = new CheckOffMergedItemCommand(itemName, unit, isChecked);

		var result = await handler.HandleAsync(command, cancellationToken);
		return result.ToNoContent();
	}

	private static async Task<IResult> GetShoppingMode(
		IQueryHandler<GetShoppingModeQuery, Result<ShoppingModeDto>> handler,
		CancellationToken cancellationToken)
	{
		var result = await handler.HandleAsync(new GetShoppingModeQuery(), cancellationToken);
		return result.ToOk();
	}

	private static async Task<IResult> StartShoppingMode(
		ICommandHandler<StartShoppingModeCommand, Result> handler,
		CancellationToken cancellationToken)
	{
		var result = await handler.HandleAsync(new StartShoppingModeCommand(), cancellationToken);
		return result.ToNoContent();
	}

	private static async Task<IResult> EndShoppingMode(
		Requests.EndShoppingMode request,
		ICommandHandler<EndShoppingModeCommand, Result> handler,
		CancellationToken cancellationToken)
	{
		var command = new EndShoppingModeCommand(request.AcceptPendingChanges);

		var result = await handler.HandleAsync(command, cancellationToken);
		return result.ToNoContent();
	}
}
