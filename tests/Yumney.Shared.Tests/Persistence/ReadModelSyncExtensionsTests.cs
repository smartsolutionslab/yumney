using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.Persistence;

public class ReadModelSyncExtensionsTests
{
	private static readonly RowIdentity<Row> ByName = new(row => row.Name, (stored, computed) => computed.Id = stored.Id);

	[Fact]
	public async Task SyncRows_ComputedRowIsNew_AddsIt()
	{
		await using var context = CreateContext();

		context.SyncRows([], [new Row { Id = 7, Name = "milk", Amount = 2 }], ByName);
		await context.SaveChangesAsync();

		(await context.Rows.SingleAsync()).Should().BeEquivalentTo(new Row { Id = 7, Name = "milk", Amount = 2 });
	}

	[Fact]
	public async Task SyncRows_ComputedRowDiffers_UpdatesTheStoredRow()
	{
		await using var context = CreateContext();
		var stored = await SeedAsync(context, new Row { Id = 1, Name = "milk", Amount = 2 });

		context.SyncRows([stored], [new Row { Id = 99, Name = "milk", Amount = 5 }], ByName);
		await context.SaveChangesAsync();

		(await context.Rows.SingleAsync()).Should().BeEquivalentTo(new Row { Id = 1, Name = "milk", Amount = 5 });
	}

	[Fact]
	public async Task SyncRows_ComputedRowIsEqual_WritesNothing()
	{
		await using var context = CreateContext();
		var stored = await SeedAsync(context, new Row { Id = 1, Name = "milk", Amount = 2 });

		context.SyncRows([stored], [new Row { Id = 99, Name = "milk", Amount = 2 }], ByName);

		context.ChangeTracker.HasChanges().Should().BeFalse();
	}

	[Fact]
	public async Task SyncRows_StoredRowIsNoLongerComputed_DeletesIt()
	{
		await using var context = CreateContext();
		var stored = await SeedAsync(context, new Row { Id = 1, Name = "milk", Amount = 2 });

		context.SyncRows([stored], [], ByName);
		await context.SaveChangesAsync();

		(await context.Rows.AnyAsync()).Should().BeFalse();
	}

	[Fact]
	public async Task SyncRows_SameKeyStoredTwice_KeepsOnlyTheFirst()
	{
		await using var context = CreateContext();
		var first = await SeedAsync(context, new Row { Id = 1, Name = "milk", Amount = 2 });
		var second = await SeedAsync(context, new Row { Id = 2, Name = "milk", Amount = 3 });

		context.SyncRows([first, second], [new Row { Id = 99, Name = "milk", Amount = 5 }], ByName);
		await context.SaveChangesAsync();

		(await context.Rows.SingleAsync()).Id.Should().Be(1);
	}

	private static async Task<Row> SeedAsync(TestContext context, Row row)
	{
		context.Rows.Add(row);
		await context.SaveChangesAsync();
		return row;
	}

	private static TestContext CreateContext() =>
		new(new DbContextOptionsBuilder<TestContext>().UseInMemoryDatabase($"sync-{Guid.NewGuid()}").Options);

	private sealed class Row
	{
		public int Id { get; set; }

		public string Name { get; set; } = default!;

		public decimal Amount { get; set; }
	}

	private sealed class TestContext(DbContextOptions<TestContext> options) : DbContext(options)
	{
		public DbSet<Row> Rows => Set<Row>();
	}
}
