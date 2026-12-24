using Microsoft.Extensions.AI;

namespace SmartSolutionsLab.Yumney.Shared.AI;

/// <summary>
/// Structured-output calls shared by the LLM adapters: one request that
/// reports a failed call instead of throwing, and a request that asks the
/// model once to repair a reply that could not be parsed.
/// </summary>
public static class StructuredChat
{
	/// <summary>
	/// Sends <paramref name="messages"/> asking for JSON matching <typeparamref name="TSchema"/>.
	/// Cancellation propagates; any other failure is passed to <paramref name="onFailure"/>.
	/// </summary>
	/// <typeparam name="TSchema">Expected response shape.</typeparam>
	/// <param name="client">The chat client.</param>
	/// <param name="messages">The conversation to send.</param>
	/// <param name="onFailure">Called with the exception when the call fails.</param>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>The response, or null when the call failed.</returns>
	public static async Task<ChatResponse?> TryGetStructuredResponseAsync<TSchema>(
		this IChatClient client,
		IEnumerable<ChatMessage> messages,
		Action<Exception> onFailure,
		CancellationToken cancellationToken)
	{
		try
		{
			return await client.GetResponseAsync(messages, LlmJson.OptionsFor<TSchema>(), cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex)
		{
			onFailure(ex);
			return null;
		}
	}

	/// <summary>
	/// Sends <paramref name="messages"/> and parses the reply. When the parsed
	/// result is not final, appends the reply and a repair prompt and tries once more.
	/// </summary>
	/// <typeparam name="TSchema">Expected response shape.</typeparam>
	/// <typeparam name="TResult">What the caller makes of a reply.</typeparam>
	/// <param name="client">The chat client.</param>
	/// <param name="messages">The conversation; the repair turn is appended to it.</param>
	/// <param name="policy">How to parse, when to retry and what to report.</param>
	/// <param name="cancellationToken">Cancels the calls.</param>
	/// <returns>The parsed result, or <see cref="RepairPolicy{TResult}.CallFailed"/> when a call failed.</returns>
	public static async Task<TResult> GetWithRepairAsync<TSchema, TResult>(
		this IChatClient client,
		List<ChatMessage> messages,
		RepairPolicy<TResult> policy,
		CancellationToken cancellationToken)
	{
		var first = await client.TryGetStructuredResponseAsync<TSchema>(messages, policy.OnCallFailed, cancellationToken);
		if (first is null) return policy.CallFailed;

		policy.OnResponse?.Invoke(first);
		var parsed = policy.Parse(first.Text, true);
		if (policy.IsFinal(parsed)) return parsed;

		policy.OnRepair();
		messages.Add(new ChatMessage(ChatRole.Assistant, first.Text));
		messages.Add(new ChatMessage(ChatRole.User, policy.RepairPrompt));

		var second = await client.TryGetStructuredResponseAsync<TSchema>(messages, policy.OnCallFailed, cancellationToken);
		if (second is null) return policy.CallFailed;

		policy.OnResponse?.Invoke(second);
		return policy.Parse(second.Text, false);
	}
}
