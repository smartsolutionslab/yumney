using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;

namespace SmartSolutionsLab.Yumney.Shared.Persistence;

// Needs a real PostgreSQL; covered by the projection tests in Yumney.Integration.Tests.
[ExcludeFromCodeCoverage]
public static class ProjectionLockExtensions
{
	/// <summary>
	/// Lets only one transaction at a time rebuild the same part of a read
	/// model. Taken before the events are read, it guarantees that whoever
	/// writes last has also seen every event the others saw. Released when the
	/// surrounding transaction ends.
	/// </summary>
	/// <param name="context">Database holding the read model; must be inside a transaction.</param>
	/// <param name="scope">What is being rebuilt, e.g. projection name and owner.</param>
	/// <param name="cancellationToken">Cancels waiting for the lock.</param>
	/// <returns>A task that completes once the lock is held.</returns>
	public static async Task LockProjectionAsync(this DbContext context, string scope, CancellationToken cancellationToken = default)
	{
		if (!context.Database.IsNpgsql()) return;

		await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({scope}, 0))", cancellationToken);
	}

	/// <summary>
	/// Same lock for modules without an inbox, whose handlers run outside a
	/// transaction: opens one, takes the lock, runs the rebuild and commits.
	/// </summary>
	/// <param name="context">Database holding the read model.</param>
	/// <param name="scope">What is being rebuilt, e.g. projection name and owner.</param>
	/// <param name="rebuild">Reads the events and saves the rows; may run again after a transient failure.</param>
	/// <param name="cancellationToken">Cancels the rebuild.</param>
	/// <returns>A task that completes once the rebuild is committed.</returns>
	public static async Task RebuildProjectionAsync(
		this DbContext context,
		string scope,
		Func<CancellationToken, Task> rebuild,
		CancellationToken cancellationToken = default)
	{
		if (!context.Database.IsNpgsql())
		{
			await rebuild(cancellationToken);
			return;
		}

		await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
		{
			context.ChangeTracker.Clear();
			await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
			await context.LockProjectionAsync(scope, cancellationToken);
			await rebuild(cancellationToken);
			await transaction.CommitAsync(cancellationToken);
		});
	}
}
