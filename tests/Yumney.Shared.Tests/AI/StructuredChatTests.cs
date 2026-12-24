using FluentAssertions;
using Microsoft.Extensions.AI;
using SmartSolutionsLab.Yumney.Shared.AI;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.AI;

public class StructuredChatTests
{
	private const string Failed = "failed";

	[Fact]
	public async Task TryGetStructuredResponseAsync_Success_RequestsTheSchemaAndReturnsTheResponse()
	{
		var client = new ReplayChatClient("{\"name\":\"soup\"}");

		var response = await client.TryGetStructuredResponseAsync<Dish>([new(ChatRole.User, "hi")], _ => { }, CancellationToken.None);

		response!.Text.Should().Be("{\"name\":\"soup\"}");
		client.Options[0]!.ResponseFormat.Should().BeOfType<ChatResponseFormatJson>().Which.Schema.Should().NotBeNull();
	}

	[Fact]
	public async Task TryGetStructuredResponseAsync_CallThrows_ReportsTheExceptionAndReturnsNull()
	{
		var client = new ReplayChatClient(new HttpRequestException("down"));
		Exception? reported = null;

		var response = await client.TryGetStructuredResponseAsync<Dish>([new(ChatRole.User, "hi")], ex => reported = ex, CancellationToken.None);

		response.Should().BeNull();
		reported.Should().BeOfType<HttpRequestException>();
	}

	[Fact]
	public async Task TryGetStructuredResponseAsync_Cancelled_Propagates()
	{
		var client = new ReplayChatClient("{}");
		using var cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		var act = () => client.TryGetStructuredResponseAsync<Dish>([new(ChatRole.User, "hi")], _ => { }, cancellation.Token);

		await act.Should().ThrowAsync<OperationCanceledException>();
	}

	[Fact]
	public async Task GetWithRepairAsync_FirstReplyParses_DoesNotRepair()
	{
		var client = new ReplayChatClient("good");
		var repairs = 0;
		var policy = Policy() with { OnRepair = () => repairs++ };

		var result = await client.GetWithRepairAsync<Dish, string>(Conversation(), policy, CancellationToken.None);

		result.Should().Be("parsed:good");
		client.Calls.Should().Be(1);
		repairs.Should().Be(0);
	}

	[Fact]
	public async Task GetWithRepairAsync_FirstReplyUnparseable_SendsReplyAndRepairPromptAndParsesLoudly()
	{
		var client = new ReplayChatClient("bad", "good");
		var attempts = new List<bool>();
		var policy = Policy() with { Parse = (reply, firstAttempt) => Record(attempts, reply, firstAttempt), RepairPrompt = "fix it" };
		var messages = Conversation();

		var result = await client.GetWithRepairAsync<Dish, string>(messages, policy, CancellationToken.None);

		result.Should().Be("parsed:good");
		attempts.Should().Equal(true, false);
		messages.Should().HaveCount(3);
		messages[1].Role.Should().Be(ChatRole.Assistant);
		messages[1].Text.Should().Be("bad");
		messages[2].Text.Should().Be("fix it");
	}

	[Fact]
	public async Task GetWithRepairAsync_RepairStillUnparseable_ReturnsTheSecondParse()
	{
		var client = new ReplayChatClient("bad", "worse");

		var result = await client.GetWithRepairAsync<Dish, string>(Conversation(), Policy(), CancellationToken.None);

		result.Should().Be("unparseable:worse");
		client.Calls.Should().Be(2);
	}

	[Fact]
	public async Task GetWithRepairAsync_CallFails_ReturnsCallFailedWithoutParsing()
	{
		var client = new ReplayChatClient(new HttpRequestException("down"));
		var parses = new List<bool>();
		var policy = Policy() with { Parse = (reply, firstAttempt) => Record(parses, reply, firstAttempt) };

		var result = await client.GetWithRepairAsync<Dish, string>(Conversation(), policy, CancellationToken.None);

		result.Should().Be(Failed);
		parses.Should().BeEmpty();
	}

	[Fact]
	public async Task GetWithRepairAsync_ReportsEveryResponse()
	{
		var client = new ReplayChatClient("bad", "good");
		var seen = new List<string>();
		var policy = Policy() with { OnResponse = response => seen.Add(response.Text) };

		await client.GetWithRepairAsync<Dish, string>(Conversation(), policy, CancellationToken.None);

		seen.Should().Equal("bad", "good");
	}

	[Fact]
	public void LlmPromptsJsonRepair_AsksForJsonOnly()
	{
		LlmPrompts.JsonRepair.Should().Contain("ONLY valid JSON");
	}

	private static List<ChatMessage> Conversation() => [new(ChatRole.User, "suggest a dish")];

	private static RepairPolicy<string> Policy() => new(
		Parse: (reply, _) => reply == "good" ? "parsed:good" : $"unparseable:{reply}",
		IsFinal: result => result.StartsWith("parsed:", StringComparison.Ordinal),
		CallFailed: Failed,
		OnCallFailed: _ => { });

	private static string Record(List<bool> attempts, string reply, bool firstAttempt)
	{
		attempts.Add(firstAttempt);
		return reply == "good" ? "parsed:good" : $"unparseable:{reply}";
	}

	private sealed record Dish(string Name);

	private sealed class ReplayChatClient : IChatClient
	{
		private readonly Queue<string> replies;
		private readonly Exception? exception;

		public ReplayChatClient(params string[] replies) => this.replies = new Queue<string>(replies);

		public ReplayChatClient(Exception exception)
		{
			replies = [];
			this.exception = exception;
		}

		public int Calls { get; private set; }

		public List<ChatOptions?> Options { get; } = [];

		public Task<ChatResponse> GetResponseAsync(
			IEnumerable<ChatMessage> messages,
			ChatOptions? options = null,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();
			Calls++;
			Options.Add(options);
			if (exception is not null) throw exception;

			return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, replies.Dequeue())));
		}

		public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
			IEnumerable<ChatMessage> messages,
			ChatOptions? options = null,
			CancellationToken cancellationToken = default) => throw new NotSupportedException();

		public object? GetService(Type serviceType, object? serviceKey = null) => null;

		public void Dispose()
		{
		}
	}
}
