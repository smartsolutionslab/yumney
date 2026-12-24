namespace SmartSolutionsLab.Yumney.Shared.Outcomes;

/// <summary>
/// The outcome of an operation that returns a <typeparamref name="T"/>: either that
/// value or the <see cref="ApiError"/> it failed with. A value and an error convert
/// implicitly, so handlers <c>return recipe;</c> or <c>return Errors.Recipe.NotFound;</c>.
/// Consumers match on the case:
/// <c>if (result is not Recipe recipe) return result.AsError();</c>.
/// </summary>
/// <typeparam name="T">The value type of the success case.</typeparam>
public union Result<T>(T, ApiError)
	where T : notnull
{
	/// <summary>
	/// The error of a failed result, for passing a failure on as a result of another
	/// type after the success pattern did not match.
	/// </summary>
	/// <returns>The error this result failed with.</returns>
	/// <exception cref="InvalidOperationException">The result is not a failure.</exception>
	public ApiError AsError() => this is ApiError error
		? error
		: throw new InvalidOperationException("Cannot take the error of a result that did not fail.");
}
