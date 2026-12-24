using Microsoft.AspNetCore.Mvc;
using SmartSolutionsLab.Yumney.Shared.Capabilities;
using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shared.Web;
using SmartSolutionsLab.Yumney.Shared.Web.Capabilities;
using SmartSolutionsLab.Yumney.Shopping.Application.Commands;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries;

namespace SmartSolutionsLab.Yumney.Shopping.Api;

/// <content>
/// The ledger behind the merged list: add, remove and freeze items, read the merged list and the ingredient balance, export.
/// </content>
public static partial class ShoppingEndpoints
{
	private static void MapItemEndpoints(RouteGroupBuilder group)
	{
		group.MapPost("/items", AddManualItem)
			.WithName("AddManualItem")
			.WithValidation<Requests.AddManualItem>()
			.Produces<AddedItemDto>(StatusCodes.Status201Created)
			.ProducesProblem(StatusCodes.Status400BadRequest);

		group.MapDelete("/items", RemoveItem)
			.WithName("RemoveShoppingItem")
			.WithValidation<Requests.RemoveItem>()
			.Produces(StatusCodes.Status204NoContent)
			.ProducesProblem(StatusCodes.Status400BadRequest);

		group.MapGet("/merged", GetMerged)
			.WithName("GetMergedShoppingList")
			.WithCapability(
				name: "get_merged_shopping_list",
				description: "Fetch the user's merged active shopping list across all open lists ('what's on my shopping list?', 'do I still need eggs?').",
				surfaces: CapabilitySurface.All)
			.Produces<MergedShoppingListDto>();

		group.MapPost("/items/freeze", MarkAsFrozen)
			.WithName("MarkItemAsFrozen")
			.WithValidation<Requests.MarkAsFrozen>()
			.Produces(StatusCodes.Status204NoContent)
			.ProducesValidationProblem();

		group.MapGet("/balance", GetBalance)
			.WithName("GetIngredientBalance")
			.Produces<IngredientBalanceDto>();

		group.MapGet("/export", Export)
			.WithName("ExportShoppingList")
			.Produces<string>(contentType: MediaTypes.TextPlain);
	}

	private static async Task<IResult> AddManualItem(
		Requests.AddManualItem request,
		ICommandHandler<AddManualItemCommand, Result<AddedItemDto>> handler,
		CancellationToken cancellationToken)
	{
		var (itemName, quantity, source) = request;
		var command = new AddManualItemCommand(itemName, quantity, source);

		var result = await handler.HandleAsync(command, cancellationToken);

		// Ledger items have no route of their own; they are read through the merged list.
		return result.ToCreated("/api/v1/shopping-lists/merged");
	}

	private static async Task<IResult> RemoveItem(
		[FromBody] Requests.RemoveItem request,
		ICommandHandler<RemoveShoppingItemCommand, Result> handler,
		CancellationToken cancellationToken)
	{
		var (itemName, quantity, reason) = request;
		var command = new RemoveShoppingItemCommand(itemName, quantity, reason);

		var result = await handler.HandleAsync(command, cancellationToken);
		return result.ToNoContent();
	}

	private static async Task<IResult> GetMerged(
		IQueryHandler<GetMergedShoppingListQuery, Result<MergedShoppingListDto>> handler,
		CancellationToken cancellationToken,
		bool includePastBought = false)
	{
		var result = await handler.HandleAsync(new GetMergedShoppingListQuery(includePastBought), cancellationToken);
		return result.ToOk();
	}

	private static async Task<IResult> MarkAsFrozen(
		Requests.MarkAsFrozen request,
		ICommandHandler<MarkAsFrozenCommand, Result> handler,
		CancellationToken cancellationToken)
	{
		var (itemName, unit) = request.ToValueObjects();
		var command = new MarkAsFrozenCommand(itemName, unit);

		var result = await handler.HandleAsync(command, cancellationToken);
		return result.ToNoContent();
	}

	private static async Task<IResult> GetBalance(
		IQueryHandler<GetIngredientBalanceQuery, Result<IngredientBalanceDto>> handler,
		CancellationToken cancellationToken)
	{
		var result = await handler.HandleAsync(new GetIngredientBalanceQuery(), cancellationToken);
		return result.ToOk();
	}

	private static async Task<IResult> Export(
		IQueryHandler<ExportShoppingListQuery, Result<string>> handler,
		CancellationToken cancellationToken)
	{
		var result = await handler.HandleAsync(new ExportShoppingListQuery(), cancellationToken);
		return result.ToResult(export => Results.Text(export, MediaTypes.TextPlain));
	}
}
