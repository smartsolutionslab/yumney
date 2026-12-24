using SmartSolutionsLab.Yumney.Shared.Capabilities;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shared.Paging;
using SmartSolutionsLab.Yumney.Shared.Web;
using SmartSolutionsLab.Yumney.Shared.Web.Capabilities;
using SmartSolutionsLab.Yumney.Shopping.Application.Commands;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using SmartSolutionsLab.Yumney.Shopping.Application.Queries;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Api;

/// <content>
/// Shopping lists: create (by hand or from recipes), read, and tick items off a single list.
/// </content>
public static partial class ShoppingEndpoints
{
	private static void MapListEndpoints(RouteGroupBuilder group)
	{
		group.MapPost("/", Create)
			.WithName("CreateShoppingList")
			.WithValidation<Requests.CreateShoppingList>()
			.Produces<ShoppingListDetailDto>(StatusCodes.Status201Created)
			.ProducesValidationProblem();

		group.MapPost("/from-recipes", CreateFromRecipes)
			.WithName("CreateShoppingListFromRecipes")
			.WithValidation<Requests.CreateFromRecipes>()
			.WithCapability(
				name: "create_shopping_list_from_recipes",
				description: "Create a new shopping list sourced from one or more recipes ('make a shopping list for spaghetti and risotto').",
				surfaces: CapabilitySurface.Chat | CapabilitySurface.Mcp)
			.Produces<ShoppingListDetailDto>(StatusCodes.Status201Created)
			.ProducesValidationProblem();

		group.MapGet("/", GetAll)
			.WithName("GetShoppingLists")
			.Produces<PagedResult<ShoppingListSummaryDto>>();

		group.MapGet("/{identifier:guid}", GetById)
			.WithName("GetShoppingListById")
			.Produces<ShoppingListDetailDto>()
			.ProducesProblem(StatusCodes.Status404NotFound);

		group.MapPut("/{identifier:guid}/items/{itemId:guid}/check", CheckOffItem)
			.WithName("CheckOffItem")
			.Produces(StatusCodes.Status204NoContent)
			.ProducesProblem(StatusCodes.Status404NotFound);

		group.MapPut("/{identifier:guid}/check-all", CheckOffAllItems)
			.WithName("CheckOffAllItems")
			.Produces(StatusCodes.Status204NoContent)
			.ProducesProblem(StatusCodes.Status404NotFound);
	}

	private static async Task<IResult> Create(
		Requests.CreateShoppingList request,
		ICommandHandler<CreateShoppingListCommand, Result<ShoppingListDetailDto>> handler,
		CancellationToken cancellationToken)
	{
		var (title, items, recipeReference) = request.ToValueObjects();
		var command = new CreateShoppingListCommand(title, items, recipeReference);

		var result = await handler.HandleAsync(command, cancellationToken);
		return result.ToCreated(shoppingList => $"/api/v1/shopping-lists/{shoppingList.Identifier}");
	}

	private static async Task<IResult> CreateFromRecipes(
		Requests.CreateFromRecipes request,
		ICommandHandler<CreateShoppingListFromRecipesCommand, Result<ShoppingListDetailDto>> handler,
		CancellationToken cancellationToken)
	{
		var (title, recipes) = request.ToValueObjects();
		var command = new CreateShoppingListFromRecipesCommand(title, recipes);

		var result = await handler.HandleAsync(command, cancellationToken);
		return result.ToCreated(shoppingList => $"/api/v1/shopping-lists/{shoppingList.Identifier}");
	}

	private static async Task<IResult> GetAll(
		IQueryHandler<GetShoppingListsQuery, Result<PagedResult<ShoppingListSummaryDto>>> handler,
		int page = PagingOptions.DefaultPage,
		int pageSize = PagingOptions.DefaultPageSize,
		string sortBy = "Date",
		SortDirection sortDirection = SortDirection.Descending,
		CancellationToken cancellationToken = default)
	{
		var query = new GetShoppingListsQuery(
			PagingOptions.From(page, pageSize),
			SortingOptions<ShoppingListSortField>.Parse(sortBy, sortDirection, ShoppingListSortField.Date));

		var result = await handler.HandleAsync(query, cancellationToken);
		return result.ToOk();
	}

	private static async Task<IResult> GetById(
		Guid identifier,
		IQueryHandler<GetShoppingListByIdQuery, Result<ShoppingListDetailDto>> handler,
		CancellationToken cancellationToken)
	{
		var query = new GetShoppingListByIdQuery(ShoppingListIdentifier.From(identifier));
		var result = await handler.HandleAsync(query, cancellationToken);

		return result.ToOk();
	}

	private static async Task<IResult> CheckOffItem(
		Guid identifier,
		Guid itemId,
		Requests.CheckOffItem request,
		ICommandHandler<CheckOffItemCommand, Result> handler,
		CancellationToken cancellationToken)
	{
		var command = new CheckOffItemCommand(
			ShoppingListIdentifier.From(identifier),
			ShoppingListItemIdentifier.From(itemId),
			request.IsChecked);

		var result = await handler.HandleAsync(command, cancellationToken);
		return result.ToNoContent();
	}

	private static async Task<IResult> CheckOffAllItems(
		Guid identifier,
		Requests.CheckOffItem request,
		ICommandHandler<CheckOffAllItemsCommand, Result> handler,
		CancellationToken cancellationToken)
	{
		var command = new CheckOffAllItemsCommand(ShoppingListIdentifier.From(identifier), request.IsChecked);

		var result = await handler.HandleAsync(command, cancellationToken);
		return result.ToNoContent();
	}
}
