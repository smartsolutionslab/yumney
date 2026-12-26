using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Npgsql;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.Persistence;

public class PooledConnectionStringExtensionsTests
{
	[Fact]
	public void GetPooledConnectionString_PlainString_LimitsThePoolAndNamesIt()
	{
		var result = Resolve("Host=server;Database=recipesdb;Username=user;Password=secret");

		var connection = new NpgsqlConnectionStringBuilder(result);
		connection.MaxPoolSize.Should().Be(15);
		connection.ConnectionIdleLifetime.Should().Be(60);
		connection.ApplicationName.Should().Be("recipesdb-data");
		connection.Host.Should().Be("server");
		connection.Password.Should().Be("secret");
	}

	[Theory]
	[InlineData("Maximum Pool Size=40")]
	[InlineData("MaxPoolSize=40")]
	public void GetPooledConnectionString_LimitConfigured_KeepsIt(string setting)
	{
		var result = Resolve($"Host=server;{setting}");

		new NpgsqlConnectionStringBuilder(result).MaxPoolSize.Should().Be(40);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	public void GetPooledConnectionString_NotConfigured_ReturnsItUnchanged(string? configured)
	{
		Resolve(configured).Should().Be(configured);
	}

	private static string? Resolve(string? configured) =>
		new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:recipesdb"] = configured })
			.Build()
			.GetPooledConnectionString("recipesdb", "data");
}
