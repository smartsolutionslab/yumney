using FluentAssertions;
using SmartSolutionsLab.Yumney.Shared.Outcomes;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Tests.Common;

public class ResultTests
{
	private static readonly ApiError TestError = new("TEST_ERROR", "Something went wrong", 500);
	private static readonly ApiError NotFoundError = new("NOT_FOUND", "Not found", 404);

	[Fact]
	public void Ok_MatchesTheSuccessCase()
	{
		Result result = Result.Ok;

		(result is Success).Should().BeTrue();
	}

	[Fact]
	public void ImplicitConversion_FromApiError_MatchesTheErrorCase()
	{
		Result result = TestError;

		(result is ApiError error ? error : null).Should().Be(TestError);
	}

	[Fact]
	public void AsError_FailedResult_ReturnsTheError()
	{
		Result result = TestError;

		result.AsError().Should().Be(TestError);
	}

	[Fact]
	public void AsError_SuccessfulResult_ThrowsInvalidOperationException()
	{
		Result result = Result.Ok;

		var act = () => result.AsError();

		act.Should().Throw<InvalidOperationException>();
	}

	[Fact]
	public void GenericImplicitConversion_FromValue_MatchesTheValueCase()
	{
		Result<int> result = 42;

		(result is int value ? value : 0).Should().Be(42);
	}

	[Fact]
	public void GenericImplicitConversion_FromApiError_MatchesTheErrorCase()
	{
		Result<int> result = NotFoundError;

		(result is ApiError error ? error : null).Should().Be(NotFoundError);
	}

	[Fact]
	public void GenericFailure_DoesNotMatchTheValueCase()
	{
		Result<int> result = NotFoundError;

		(result is int).Should().BeFalse();
	}

	[Fact]
	public void GenericAsError_FailedResult_ReturnsTheError()
	{
		Result<int> result = NotFoundError;

		result.AsError().Should().Be(NotFoundError);
	}

	[Fact]
	public void GenericAsError_SuccessfulResult_ThrowsInvalidOperationException()
	{
		Result<int> result = 42;

		var act = () => result.AsError();

		act.Should().Throw<InvalidOperationException>();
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
