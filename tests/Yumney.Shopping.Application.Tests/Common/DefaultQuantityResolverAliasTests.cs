using FluentAssertions;
using SmartSolutionsLab.Yumney.Shopping.Application.Common;
using Xunit;

namespace SmartSolutionsLab.Yumney.Shopping.Application.Tests.Common;

// Every spelling the resolver knows, in English and German (with and without
// umlauts), must land on its group's default: a typo in one alias silently
// drops that item back to "1 pc".
public class DefaultQuantityResolverAliasTests
{
	private static readonly (decimal Amount, string Unit, string Names)[] Groups =
	[
		(1m, "L", "milk|milch|cream|sahne|schlagsahne|juice|saft|water|wasser|broth|bruehe|brühe|stock|fond"),
		(0.5m, "L", "oil|oel|öl|olive oil|olivenoel|olivenöl|vegetable oil|pflanzenoel|pflanzenöl"),
		(6m, "pc", "egg|eggs|ei|eier"),
		(250m, "g", "butter|cheese|kaese|käse"),
		(500m, "g", "yogurt|joghurt"),
		(200m, "g", "sour cream|schmand|saure sahne"),
		(500m, "g", "chicken|haehnchen|hähnchen|huhn|beef|rindfleisch|rind|pork|schweinefleisch|schwein"),
		(500m, "g", "ground beef|hackfleisch|gehacktes|salmon|lachs|fish|fisch|shrimp|garnelen|garnele"),
		(1m, "kg", "flour|mehl|sugar|zucker|rice|reis"),
		(500m, "g", "pasta|nudeln"),
		(1m, "pc", "baking powder|backpulver|yeast|hefe|salt|salz|pepper|pfeffer|bread|brot"),
		(1m, "pc", "onion|zwiebel|garlic|knoblauch|potato|kartoffel|tomato|tomate|carrot|karotte|moehre|möhre"),
		(1m, "pc", "cucumber|gurke|lettuce|salat|lemon|zitrone"),
	];

	public static TheoryData<string, decimal, string> KnownItems()
	{
		var data = new TheoryData<string, decimal, string>();
		foreach (var (amount, unit, names) in Groups)
		{
			foreach (var name in names.Split('|'))
			{
				data.Add(name, amount, unit);
			}
		}

		return data;
	}

	[Theory]
	[MemberData(nameof(KnownItems))]
	public void Resolve_KnownItem_ReturnsItsGroupDefault(string item, decimal amount, string unit)
	{
		var result = DefaultQuantityResolver.Resolve(item);

		result.Amount.Value.Should().Be(amount);
		result.Unit!.Value.Should().Be(unit);
	}

	[Theory]
	[InlineData("liquid", 1, "L")]
	[InlineData("dairy", 250, "g")]
	[InlineData("meat", 500, "g")]
	[InlineData("fish", 500, "g")]
	[InlineData("vegetable", 1, "pc")]
	[InlineData("fruit", 1, "pc")]
	[InlineData("baking", 1, "pc")]
	[InlineData("household", 1, "pc")]
	public void Resolve_UnknownItemInKnownCategory_ReturnsCategoryDefault(string category, decimal amount, string unit)
	{
		var result = DefaultQuantityResolver.Resolve("dragon fruit", category);

		result.Amount.Value.Should().Be(amount);
		result.Unit!.Value.Should().Be(unit);
	}

	[Theory]
	[InlineData("Onions", 1, "pc")]
	[InlineData("carrots", 1, "pc")]
	[InlineData("lemons", 1, "pc")]
	public void Resolve_SimplePlural_FallsBackToTheSingular(string item, decimal amount, string unit)
	{
		var result = DefaultQuantityResolver.Resolve(item, "meat");

		result.Amount.Value.Should().Be(amount);
		result.Unit!.Value.Should().Be(unit);
	}

	[Fact]
	public void Resolve_WordEndingInDoubleS_IsNotSingularised()
	{
		var result = DefaultQuantityResolver.Resolve("grass", "meat");

		result.Amount.Value.Should().Be(500m);
	}
}
