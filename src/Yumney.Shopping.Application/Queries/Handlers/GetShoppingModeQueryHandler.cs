using SmartSolutionsLab.Yumney.Shared.Common;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using SmartSolutionsLab.Yumney.Shopping.Application.DTOs;
using SmartSolutionsLab.Yumney.Shopping.Domain.ShoppingLedger;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Queries.Handlers;

/// <summary>
/// Shopping mode lives only on the event-sourced ledger (no projection), so this reads the
/// ledger itself: one small stream per user.
/// </summary>
/// <param name="eventStore">Event store holding the user's ledger.</param>
/// <param name="currentUser">The signed-in user.</param>
public sealed class GetShoppingModeQueryHandler(IShoppingEventStore eventStore, ICurrentUser currentUser)
	: IQueryHandler<GetShoppingModeQuery, Result<ShoppingModeDto>>
{
	public async Task<Result<ShoppingModeDto>> HandleAsync(GetShoppingModeQuery query, CancellationToken cancellationToken = default)
	{
		var ledger = await eventStore.FindAsync(currentUser.AsOwner(), cancellationToken);
		return ledger is null ? ShoppingLedgerMappingExtensions.InactiveShoppingMode : ledger.ToShoppingModeDto();
	}
}
