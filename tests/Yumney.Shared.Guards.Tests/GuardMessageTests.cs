using FluentAssertions;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shared.Guards.Tests;

// Messages and exact boundaries: callers surface GuardException messages as
// validation errors, so their wording and the inclusive limits are contract.
public class GuardMessageTests
{
	private enum Colour
	{
		Red,
		Green,
	}

	public static TheoryData<Action, string> FailingGuards()
	{
		const string blank = " ";
		const string longText = "abcdef";
		const string shortText = "ab";
		const string notAnEmail = "nope";
		const string mismatch = "abc";
		const string ftpUrl = "ftp://example.com";
		const string colourName = "blue";
		const int zero = 0;
		const int minusOne = -1;
		const int eleven = 11;
		string? missing = null;

		return new()
		{
			{ () => Ensure.That(blank).IsNotNullOrWhiteSpace(), "blank must not be null or whitespace." },
			{ () => Ensure.That(longText).HasMaxLength(5), "longText must not exceed 5 characters." },
			{ () => Ensure.That(shortText).HasMinLength(3), "shortText must be at least 3 characters." },
			{ () => Ensure.That(notAnEmail).IsValidEmail(), "notAnEmail must be a valid email address." },
			{ () => Ensure.That(mismatch).Matches("^[0-9]+$"), "mismatch must match the required pattern." },
			{ () => Ensure.That(ftpUrl).IsValidUrl(), "ftpUrl must be a valid HTTP(S) URL." },
			{ () => Ensure.That(colourName).IsOneOf("red", "green"), "colourName must be one of: red, green." },
			{ () => Ensure.That(zero).IsPositive(), "zero must be positive." },
			{ () => Ensure.That(minusOne).IsNotNegative(), "minusOne must not be negative." },
			{ () => Ensure.That(eleven).IsInRange(1, 10), "eleven must be between 1 and 10." },
			{ () => Ensure.That(Guid.Empty).IsNotEmpty(), "Guid.Empty must not be empty." },
			{ () => Ensure.That(missing!).IsNotNull(), "missing must not be null." },
		};
	}

	[Theory]
	[MemberData(nameof(FailingGuards))]
	public void Guard_Failing_ThrowsWithDescriptiveMessage(Action act, string expectedMessage)
	{
		act.Should().Throw<GuardException>().Which.Message.Should().Be(expectedMessage);
	}

	[Fact]
	public void HasMaxLength_ExactlyAtLimit_DoesNotThrow()
	{
		var act = () => Ensure.That("abcde").HasMaxLength(5);

		act.Should().NotThrow();
	}

	[Fact]
	public void HasMinLength_ExactlyAtLimit_DoesNotThrow()
	{
		var act = () => Ensure.That("abc").HasMinLength(3);

		act.Should().NotThrow();
	}

	[Fact]
	public void HasMinLength_Null_ThrowsGuardException()
	{
		string? value = null;

		var act = () => Ensure.That(value!).HasMinLength(1);

		act.Should().Throw<GuardException>();
	}

	[Theory]
	[InlineData(1)]
	[InlineData(10)]
	public void IsInRange_AtEitherBound_DoesNotThrow(int value)
	{
		var act = () => Ensure.That(value).IsInRange(1, 10);

		act.Should().NotThrow();
	}

	[Fact]
	public void IsDefinedEnum_DefinedValue_DoesNotThrow()
	{
		var act = () => Ensure.That(Colour.Green).IsDefinedEnum();

		act.Should().NotThrow();
	}

	[Fact]
	public void IsDefinedEnum_UndefinedValue_ThrowsWithTypeName()
	{
		var colour = (Colour)42;

		var act = () => Ensure.That(colour).IsDefinedEnum();

		act.Should().Throw<GuardException>().Which.Message.Should().Be("colour is not a valid Colour.");
	}

	[Fact]
	public void IsNotEmpty_ReadOnlyList_WithItems_DoesNotThrow()
	{
		IReadOnlyList<int> items = [1];

		var act = () => Ensure.That(items).IsNotEmpty();

		act.Should().NotThrow();
	}

	[Fact]
	public void IsNotEmpty_ReadOnlyList_Empty_ThrowsWithMessage()
	{
		IReadOnlyList<int> items = [];

		var act = () => Ensure.That(items).IsNotEmpty();

		act.Should().Throw<GuardException>().Which.Message.Should().Be("items must not be empty.");
	}

	[Fact]
	public void IsNotEmpty_ReadOnlyList_Null_ThrowsGuardException()
	{
		IReadOnlyList<int>? items = null;

		var act = () => Ensure.That(items!).IsNotEmpty();

		act.Should().Throw<GuardException>();
	}

	[Fact]
	public void IsNotEmpty_Enumerable_WithItems_DoesNotThrow()
	{
		IEnumerable<int> items = Enumerable.Range(1, 1);

		var act = () => Ensure.That(items).IsNotEmpty();

		act.Should().NotThrow();
	}

	[Fact]
	public void IsNotEmpty_Enumerable_Empty_ThrowsWithMessage()
	{
		IEnumerable<int> items = Enumerable.Empty<int>();

		var act = () => Ensure.That(items).IsNotEmpty();

		act.Should().Throw<GuardException>().Which.Message.Should().Be("items must not be empty.");
	}

	[Fact]
	public void IsNotEmpty_Enumerable_Null_ThrowsGuardException()
	{
		IEnumerable<int>? items = null;

		var act = () => Ensure.That(items!).IsNotEmpty();

		act.Should().Throw<GuardException>();
	}
}
