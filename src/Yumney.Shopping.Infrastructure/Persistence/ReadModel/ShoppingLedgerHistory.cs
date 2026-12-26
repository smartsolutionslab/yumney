using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Abstractions;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.ReadModel;

/// <summary>
/// The owner's ledger events in the order they happened. The bus delivers them
/// in any order and sometimes twice, so projections take the order from here.
/// </summary>
internal static class ShoppingLedgerHistory
{
	public static async Task<IReadOnlyList<IDomainEvent>> LoadLedgerHistoryAsync(
		this ShoppingDbContext context,
		string ownerId,
		CancellationToken cancellationToken)
	{
		var stored = await context.ShoppingEvents
			.AsNoTracking()
			.Where(row => context.ShoppingAggregates.Any(ledger => ledger.OwnerId == ownerId && ledger.AggregateId == row.AggregateId))
			.OrderBy(row => row.Version)
			.ToListAsync(cancellationToken);

		return
		[
			.. stored
				.Select(row => ShoppingLedgerEventSerializer.Instance.Deserialize(row.EventType, row.EventData))
				.OfType<IDomainEvent>(),
		];
	}

	// PostgreSQL keeps microseconds; anything finer would make every row look changed.
	public static DateTime HappenedAt(this IDomainEvent domainEvent) =>
		new(domainEvent.OccurredOn.Ticks - (domainEvent.OccurredOn.Ticks % TimeSpan.TicksPerMicrosecond), DateTimeKind.Utc);
}
