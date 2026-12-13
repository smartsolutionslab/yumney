using System.Runtime.CompilerServices;
using SmartSolutionsLab.Yumney.Shared.Outcomes;

namespace SmartSolutionsLab.Yumney.Shared.CQRS.Decorators;

/// <summary>
/// Tells the logging decorators whether a handler's return value is a failed
/// <see cref="Result"/> / <see cref="Result{T}"/>, whatever its value type. Both are
/// unions, so the failure case is an <see cref="ApiError"/> behind <see cref="IUnion"/>.
/// </summary>
internal static class ResultInspector
{
	public static bool IsFailure<TResult>(TResult result, out string? errorCode, out string? errorMessage)
	{
		errorCode = null;
		errorMessage = null;

		if (result is not IUnion { Value: ApiError error }) return false;

		errorCode = error.Code;
		errorMessage = error.Message;
		return true;
	}
}
