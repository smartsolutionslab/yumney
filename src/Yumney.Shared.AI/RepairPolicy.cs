using Microsoft.Extensions.AI;

namespace SmartSolutionsLab.Yumney.Shared.AI;

/// <summary>How <see cref="StructuredChat.GetWithRepairAsync{TSchema, TResult}"/> treats replies.</summary>
/// <typeparam name="TResult">What the caller makes of a reply.</typeparam>
/// <param name="Parse">Turns reply text into a result; the flag is true on the first attempt, so failures can stay quiet until the repair also fails.</param>
/// <param name="IsFinal">Whether a parsed result ends the call (success, or a failure a repair can't fix).</param>
/// <param name="CallFailed">The result when a call itself fails.</param>
/// <param name="OnCallFailed">Called with the exception when a call fails.</param>
public sealed record RepairPolicy<TResult>(
	Func<string, bool, TResult> Parse,
	Func<TResult, bool> IsFinal,
	TResult CallFailed,
	Action<Exception> OnCallFailed)
{
	/// <summary>Gets the action called before the repair request is sent.</summary>
	public Action OnRepair { get; init; } = static () => { };

	/// <summary>Gets the action called with every successful response (e.g. for telemetry tags).</summary>
	public Action<ChatResponse>? OnResponse { get; init; }

	/// <summary>Gets the prompt that asks the model to repair its previous reply.</summary>
	public string RepairPrompt { get; init; } = LlmPrompts.JsonRepair;
}
