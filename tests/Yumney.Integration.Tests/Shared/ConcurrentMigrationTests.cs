using System.Collections.Concurrent;
using Aspire.Hosting.Testing;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;
using SmartSolutionsLab.Yumney.Integration.Tests.Fixtures;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.MigrationRunner;
using SmartSolutionsLab.Yumney.Recipes.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Users.Infrastructure.Persistence;
using Xunit;

namespace SmartSolutionsLab.Yumney.Integration.Tests.Shared;

/// <summary>
/// Two migration runners start at the same time on empty databases (US-140, TC-140-02):
/// one applies the migrations of a module, the other waits and finds nothing to do.
/// </summary>
/// <param name="fixture">Shared Aspire host providing PostgreSQL.</param>
[Collection(AspireCollection.Name)]
public class ConcurrentMigrationTests(AspireFixture fixture) : IAsyncLifetime
{
	private static readonly string[] Modules = ["Recipes", "Users", "Shopping", "MealPlan"];

	private readonly string suffix = Guid.NewGuid().ToString("N");
	private string serverConnection = string.Empty;

	public async Task InitializeAsync()
	{
		serverConnection = (await fixture.App.GetConnectionStringAsync("recipesdb"))!;
		foreach (var module in Modules) await ExecuteAsync($"CREATE DATABASE \"{DatabaseOf(module)}\"");
	}

	public async Task DisposeAsync()
	{
		foreach (var module in Modules) await ExecuteAsync($"DROP DATABASE IF EXISTS \"{DatabaseOf(module)}\" WITH (FORCE)");
	}

	[Fact]
	public async Task ExecuteAsync_TwoRunnersAtOnce_OnlyOneAppliesTheMigrationsOfAModule()
	{
		var log = new ConcurrentQueue<(LogLevel Level, string Message)>();

		await Task.WhenAll(RunMigrationsAsync(log), RunMigrationsAsync(log));

		log.Where(entry => entry.Level >= LogLevel.Error).Should().BeEmpty();
		foreach (var module in Modules)
		{
			log.Should().ContainSingle(entry => entry.Message.StartsWith($"{module}: applying", StringComparison.Ordinal));
			log.Should().ContainSingle(entry => entry.Message == $"{module}: no pending migrations");
		}
	}

	private async Task RunMigrationsAsync(ConcurrentQueue<(LogLevel Level, string Message)> log)
	{
		await using var services = new ServiceCollection()
			.AddDbContext<RecipesDbContext>(options => options.UseNpgsql(ConnectionTo("Recipes")))
			.AddDbContext<UsersDbContext>(options => options.UseNpgsql(ConnectionTo("Users")))
			.AddDbContext<ShoppingDbContext>(options => options.UseNpgsql(ConnectionTo("Shopping")))
			.AddDbContext<MealPlanDbContext>(options => options.UseNpgsql(ConnectionTo("MealPlan")))
			.BuildServiceProvider();
		using var worker = new MigrationWorker(
			services,
			Substitute.For<IHostApplicationLifetime>(),
			Options.Create(new PersistenceOptions()),
			new RecordingLogger(log));

		await worker.StartAsync(CancellationToken.None);
		await worker.ExecuteTask!;
	}

	private string DatabaseOf(string module) => $"migration-race-{module}-{suffix}";

	private string ConnectionTo(string module) =>
		new NpgsqlConnectionStringBuilder(serverConnection) { Database = DatabaseOf(module), Pooling = false }.ConnectionString;

	private async Task ExecuteAsync(string sql)
	{
		await using var connection = new NpgsqlConnection(serverConnection);
		await connection.OpenAsync();
		await using var command = connection.CreateCommand();
		command.CommandText = sql;
		await command.ExecuteNonQueryAsync();
	}

	private sealed class RecordingLogger(ConcurrentQueue<(LogLevel Level, string Message)> log) : ILogger<MigrationWorker>
	{
		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
			log.Enqueue((logLevel, $"{formatter(state, exception)}{exception}"));
	}
}
