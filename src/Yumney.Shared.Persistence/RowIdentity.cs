namespace SmartSolutionsLab.Yumney.Shared.Persistence;

/// <summary>
/// How <see cref="ReadModelSyncExtensions.SyncRows{TRow}"/> recognises a stored row.
/// </summary>
/// <typeparam name="TRow">The read-model row.</typeparam>
/// <param name="KeyOf">Natural key of a row; compared by value.</param>
/// <param name="KeepFromStored">Copies what must survive from the stored row (first) to the computed one (second), at least the primary key.</param>
public sealed record RowIdentity<TRow>(Func<TRow, object> KeyOf, Action<TRow, TRow> KeepFromStored)
	where TRow : class;
