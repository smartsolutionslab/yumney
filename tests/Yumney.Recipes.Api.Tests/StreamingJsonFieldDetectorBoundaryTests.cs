using FluentAssertions;
using Xunit;

namespace SmartSolutionsLab.Yumney.Recipes.Api.Tests;

/// <summary>Chunk borders, nesting and whitespace: the model may split its JSON at any character.</summary>
public class StreamingJsonFieldDetectorBoundaryTests
{
	[Theory]
	[InlineData("title")]
	[InlineData("description")]
	[InlineData("language")]
	[InlineData("difficulty")]
	[InlineData("imageUrl")]
	public void Consume_TopLevelTextField_IsReported(string field)
	{
		var detector = new StreamingJsonFieldDetector();

		var events = detector.Consume($$"""{"{{field}}":"value"}""").ToList();

		events.Should().Equal((field, "value"));
	}

	[Fact]
	public void Consume_OneCharacterAtATime_ReportsEveryFieldOnce()
	{
		var detector = new StreamingJsonFieldDetector();
		const string json = """{ "title" : "Crème \"au\" lait\n" , "servings" : 4 , "difficulty" : "easy" }""";

		var events = json.SelectMany(character => detector.Consume(character.ToString()).ToList()).ToList();

		events.Should().Equal(("title", "Crème \"au\" lait\n"), ("difficulty", "easy"));
	}

	[Theory]
	[InlineData("""{"nutrition":{"title":"inner"},"title":"outer"}""")]
	[InlineData("""{"steps":[{"title":"inner"}],"title":"outer"}""")]
	[InlineData("""{"tags":["title"],"title":"outer"}""")]
	public void Consume_FieldAfterNestedValue_ReportsTheTopLevelOne(string json)
	{
		var detector = new StreamingJsonFieldDetector();

		var events = detector.Consume(json).ToList();

		events.Should().Equal(("title", "outer"));
	}

	[Fact]
	public void Consume_FieldNameUsedAsValue_IsNotAField()
	{
		var detector = new StreamingJsonFieldDetector();

		var events = detector.Consume("""{"category":"title","difficulty":"easy"}""").ToList();

		events.Should().Equal(("difficulty", "easy"));
	}
}
