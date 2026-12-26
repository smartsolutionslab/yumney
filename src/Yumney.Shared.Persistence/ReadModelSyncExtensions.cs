using Microsoft.EntityFrameworkCore;

namespace SmartSolutionsLab.Yumney.Shared.Persistence;

public static class ReadModelSyncExtensions
{
	/// <summary>
	/// Makes the stored rows equal to the computed ones: adds missing rows,
	/// updates changed ones and deletes the rest. Unchanged rows cause no write.
	/// The caller saves.
	/// </summary>
	/// <typeparam name="TRow">The read-model row.</typeparam>
	/// <param name="context">Database the stored rows are tracked by.</param>
	/// <param name="stored">Tracked rows as they are now.</param>
	/// <param name="computed">Rows as they should be; at most one per key.</param>
	/// <param name="identity">How to match both sides.</param>
	public static void SyncRows<TRow>(
		this DbContext context,
		IReadOnlyCollection<TRow> stored,
		IReadOnlyCollection<TRow> computed,
		RowIdentity<TRow> identity)
		where TRow : class
	{
		var missing = computed.ToDictionary(identity.KeyOf);

		foreach (var row in stored)
		{
			if (missing.Remove(identity.KeyOf(row), out var target))
			{
				identity.KeepFromStored(row, target);
				context.Entry(row).CurrentValues.SetValues(target);
			}
			else
			{
				context.Remove(row);
			}
		}

		context.AddRange(missing.Values);
	}

	/// <summary>Sets the timestamp of every row the next save will add or change.</summary>
	/// <param name="context">Database the rows are tracked by.</param>
	/// <param name="now">Time of the change.</param>
	public static void StampChangedRows(this DbContext context, DateTime now)
	{
		var changed = context.ChangeTracker.Entries<ITimestampedRow>()
			.Where(entry => entry.State is EntityState.Added or EntityState.Modified)
			.ToList();

		foreach (var entry in changed)
		{
			entry.Entity.LastUpdated = now;
		}
	}
}
