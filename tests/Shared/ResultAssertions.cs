using SmartSolutionsLab.Yumney.Shared.Outcomes;
using Xunit.Sdk;

namespace SmartSolutionsLab.Yumney.Testing;

/// <summary>
/// Assertions that unwrap a result union in tests: <c>result.ShouldSucceed()</c> hands
/// back the value, <c>result.ShouldFail()</c> the error, and either fails the test
/// with the other case in the message. Compiled into every test project through
/// <c>tests/Directory.Build.props</c>.
/// </summary>
internal static class ResultAssertions
{
	public static T ShouldSucceed<T>(this Result<T> result)
		where T : notnull
	{
		return result is T value
			? value
			: throw new XunitException($"Expected a successful result, but it {Describe(result.Value)}.");
	}

	public static ApiError ShouldFail<T>(this Result<T> result)
		where T : notnull
	{
		return result is ApiError error
			? error
			: throw new XunitException($"Expected a failed result, but it {Describe(result.Value)}.");
	}

	public static Success ShouldSucceed(this Result result)
	{
		return result is Success success
			? success
			: throw new XunitException($"Expected a successful result, but it {Describe(result.Value)}.");
	}

	public static ApiError ShouldFail(this Result result)
	{
		return result is ApiError error
			? error
			: throw new XunitException($"Expected a failed result, but it {Describe(result.Value)}.");
	}

	private static string Describe(object? outcome) => outcome switch
	{
		ApiError error => $"failed with {error.Code}: {error.Message}",
		null => "holds neither a value nor an error",
		_ => $"succeeded with {outcome}",
	};
}
