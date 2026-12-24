using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingList;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Queries.Handlers;

public sealed class GetShoppingListByIdQueryHandler(IShoppingListEventStore eventStore, ICurrentUser currentUser)
	: IQueryHandler<GetShoppingListByIdQuery, Result<ShoppingListDetailDto>>
{
	public async Task<Result<ShoppingListDetailDto>> HandleAsync(GetShoppingListByIdQuery query, CancellationToken cancellationToken = default)
	{
		// Read from the event store: the read model lags behind, so a list created a moment ago would not be found.
		var list = await eventStore.LoadAsync(query.Identifier, cancellationToken);
		if (list.Owner != currentUser.AsOwner()) return GetShoppingListByIdErrors.AccessDenied;
		return list.ToDetailDto();
	}
}
