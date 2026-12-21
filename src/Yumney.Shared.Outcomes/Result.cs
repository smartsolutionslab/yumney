namespace SmartSolutionsLab.Yumney.Shared.Outcomes;

/// <summary>
/// The outcome of an operation without a return value: either <see cref="Outcomes.Success"/>
/// or the <see cref="ApiError"/> it failed with. Both cases convert implicitly, so handlers
/// <c>return Result.Ok;</c> or <c>return Errors.Recipe.NotFound;</c>. Match on the case
/// instead of asking for a flag: <c>if (result is ApiError error) return error;</c>.
/// </summary>
public union Result(Success, ApiError)
{
	/// <summary>Gets the successful outcome, for <c>return Result.Ok;</c>.</summary>
	public static Result Ok => default(Success);

	/// <summary>
	/// The error of a failed result, for passing a failure on after the success
	/// pattern did not match.
	/// </summary>
	/// <returns>The error this result failed with.</returns>
	/// <exception cref="InvalidOperationException">The result is not a failure.</exception>
	public ApiError AsError() => this is ApiError error
		? error
		: throw new InvalidOperationException("Cannot take the error of a result that did not fail.");
}
