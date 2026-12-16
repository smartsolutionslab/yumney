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
	public static Result<T> Success(T value)
	{
		// A successful result with a null payload is almost always a bug — the
		// caller meant to return a Failure. Reject it at the construction site
		// rather than handing back a result that matches neither case.
		ArgumentNullException.ThrowIfNull(value);
		return value;
	}

	public static Result<T> Failure(ApiError error)
	{
		ArgumentNullException.ThrowIfNull(error);
		return error;
	}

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
