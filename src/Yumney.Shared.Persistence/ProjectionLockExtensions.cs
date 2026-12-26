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
}
