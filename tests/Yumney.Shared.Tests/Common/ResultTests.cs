using FluentAssertions;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.Common;

public class ResultTests
{
	private static readonly ApiError TestError = new("TEST_ERROR", "Something went wrong", 500);
	private static readonly ApiError NotFoundError = new("NOT_FOUND", "Not found", 404);

	[Fact]
	public void Success_MatchesTheSuccessCase()
	{
		var result = Result.Success();

		(result is Success).Should().BeTrue();
	}

	[Fact]
	public void Failure_MatchesTheErrorCase()
	{
		var result = Result.Failure(TestError);

		(result is ApiError error ? error : null).Should().Be(TestError);
	}

	[Fact]
	public void Failure_WithNullError_ThrowsArgumentNullException()
	{
		var act = () => Result.Failure(null!);

		act.Should().Throw<ArgumentNullException>();
	}

	[Fact]
	public void AsError_FailedResult_ReturnsTheError()
	{
		var result = Result.Failure(TestError);

		result.AsError().Should().Be(TestError);
	}

	[Fact]
	public void AsError_SuccessfulResult_ThrowsInvalidOperationException()
	{
		var result = Result.Success();

		var act = () => result.AsError();

		act.Should().Throw<InvalidOperationException>();
	}

	[Fact]
	public void ImplicitConversion_FromApiError_ProducesFailure()
	{
		Result result = TestError;

		(result is ApiError).Should().BeTrue();
	}

	[Fact]
	public void GenericSuccess_MatchesTheValueCase()
	{
		var result = Result<int>.Success(42);

		(result is int value ? value : 0).Should().Be(42);
	}

	[Fact]
	public void GenericFailure_MatchesTheErrorCase()
	{
		var result = Result<int>.Failure(NotFoundError);

		(result is ApiError error ? error : null).Should().Be(NotFoundError);
	}

	[Fact]
	public void GenericFailure_DoesNotMatchTheValueCase()
	{
		var result = Result<int>.Failure(NotFoundError);

		(result is int).Should().BeFalse();
	}

	[Fact]
	public void GenericSuccess_WithNullValue_ThrowsArgumentNullException()
	{
		var act = () => Result<string>.Success(null!);

		act.Should().Throw<ArgumentNullException>();
	}

	[Fact]
	public void GenericFailure_WithNullError_ThrowsArgumentNullException()
	{
		var act = () => Result<int>.Failure(null!);

		act.Should().Throw<ArgumentNullException>();
	}

	[Fact]
	public void GenericAsError_FailedResult_ReturnsTheError()
	{
		var result = Result<int>.Failure(NotFoundError);

		result.AsError().Should().Be(NotFoundError);
	}

	[Fact]
	public void GenericAsError_SuccessfulResult_ThrowsInvalidOperationException()
	{
		var result = Result<int>.Success(42);

		var act = () => result.AsError();

		act.Should().Throw<InvalidOperationException>();
	}

	[Fact]
	public void SuccessOfT_OnTheNonGenericResult_ProducesTypedSuccess()
	{
		var result = Result.Success("hello");

		(result is string text ? text : null).Should().Be("hello");
	}

	[Fact]
	public void SuccessOfT_WithNullValue_ThrowsArgumentNullException()
	{
		var act = () => Result.Success<string>(null!);

		act.Should().Throw<ArgumentNullException>();
	}

	[Fact]
	public void FailureOfT_OnTheNonGenericResult_ProducesTypedFailure()
	{
		var result = Result.Failure<int>(TestError);

		(result is ApiError error ? error : null).Should().Be(TestError);
	}

	[Fact]
	public void ImplicitConversion_FromValue_ProducesSuccess()
	{
		Result<int> result = 42;

		(result is int value ? value : 0).Should().Be(42);
	}

	[Fact]
	public void GenericImplicitConversion_FromApiError_ProducesFailure()
	{
		Result<int> result = TestError;

		(result is ApiError error ? error : null).Should().Be(TestError);
	}

	[Fact]
	public void Switch_OverBothCases_IsExhaustive()
	{
		Result<int> result = 42;

		var described = result switch
		{
			int value => $"value {value}",
			ApiError error => $"error {error.Code}",
		};

		described.Should().Be("value 42");
	}
}
