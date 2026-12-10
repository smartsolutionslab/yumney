using FluentAssertions;
using Microsoft.Extensions.Logging;
using SmartSolutionsLab.Yumney.Shared.AI;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.AI;

public class MissingChatClientReporterTests
{
	[Fact]
	public async Task StartAsync_NoChatModel_LogsAtErrorLevel()
	{
		var logger = new RecordingLogger<MissingChatClientReporter>();
		var reporter = new MissingChatClientReporter(logger);

		await reporter.StartAsync(CancellationToken.None);

		logger.Entries.Single().Level.Should().Be(LogLevel.Error);
	}

	[Fact]
	public async Task StartAsync_NoChatModel_MessageNamesMissingConnection()
	{
		var logger = new RecordingLogger<MissingChatClientReporter>();
		var reporter = new MissingChatClientReporter(logger);

		await reporter.StartAsync(CancellationToken.None);

		logger.Entries.Single().Message.Should().Contain($"'{ChatClientHostBuilderExtensions.ConnectionName}'");
	}

	[Fact]
	public async Task StopAsync_AfterStart_LogsNothing()
	{
		var logger = new RecordingLogger<MissingChatClientReporter>();
		var reporter = new MissingChatClientReporter(logger);

		await reporter.StopAsync(CancellationToken.None);

		logger.Entries.Should().BeEmpty();
	}

	private sealed class RecordingLogger<TCategory> : ILogger<TCategory>
	{
		public List<(LogLevel Level, string Message)> Entries { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
			Entries.Add((logLevel, formatter(state, exception)));
	}
}
