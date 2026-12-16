using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shared.Persistence.EventStore;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.EventStore;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence.Foods;

namespace SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;

public sealed class ShoppingDbContext(DbContextOptions<ShoppingDbContext> options) : DbContext(options)
{
	public DbSet<StoredEvent> ShoppingEvents => Set<StoredEvent>();

	public DbSet<AggregateMetadata> ShoppingAggregates => Set<AggregateMetadata>();

	public DbSet<ShoppingListStoredEvent> ShoppingListEvents => Set<ShoppingListStoredEvent>();

	public DbSet<ShoppingListAggregateMetadata> ShoppingListAggregates => Set<ShoppingListAggregateMetadata>();

	public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

	public DbSet<FoodAliasRow> FoodAliases => Set<FoodAliasRow>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.ApplyConfigurationsFromAssembly(typeof(ShoppingDbContext).Assembly);
		modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());

		// Wolverine's envelope tables (under the wolverine_shopping schema) are
		// provisioned at API host startup by AutoBuildMessageStorageOnStartup —
		// not via EF migrations — because Wolverine.EntityFrameworkCore marks
		// those tables ExcludeFromMigrations() unconditionally.
	}
}
