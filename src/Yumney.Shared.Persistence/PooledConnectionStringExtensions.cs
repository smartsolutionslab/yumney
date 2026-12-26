using Microsoft.Extensions.Configuration;
using Npgsql;

namespace SmartSolutionsLab.Yumney.Shared.Persistence;

public static class PooledConnectionStringExtensions
{
	private const int MaxPoolSize = 15;
	private const int IdleLifetimeSeconds = 60;

	/// <summary>
	/// Connection string with pool limits. All modules and Keycloak share one
	/// PostgreSQL server that accepts 90 connections on staging, while Npgsql
	/// would open up to 100 per pool. A module under load should wait for a free
	/// connection instead of taking the last ones from everybody else. Values
	/// already present in the configured string win.
	/// </summary>
	/// <param name="configuration">Configuration with the connection strings.</param>
	/// <param name="name">Name of the connection string.</param>
	/// <param name="poolName">What the pool is for; shown as application name in <c>pg_stat_activity</c>.</param>
	/// <returns>The connection string, or <c>null</c> when none is configured.</returns>
	public static string? GetPooledConnectionString(this IConfiguration configuration, string name, string poolName)
	{
		var configured = configuration.GetConnectionString(name);
		if (string.IsNullOrWhiteSpace(configured)) return configured;

		var connection = new NpgsqlConnectionStringBuilder
		{
			MaxPoolSize = MaxPoolSize,
			ConnectionIdleLifetime = IdleLifetimeSeconds,
			ApplicationName = $"{name}-{poolName}",
		};
		foreach (var (key, value) in new NpgsqlConnectionStringBuilder(configured))
		{
			connection[key] = value;
		}

		return connection.ConnectionString;
	}
}
