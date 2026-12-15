namespace SmartSolutionsLab.Yumney.Shared.Quantities.Foods;

#pragma warning disable SA1601
public static partial class FoodCatalog
#pragma warning restore SA1601
{
	private static CatalogEntry[] Dairy() => In(
		IngredientCategory.Dairy,
		("milk", "Milch", "milk", ["vollmilch", "whole milk"]),
		("butter", "Butter", "butter", []),
		("egg", "Eier", "eggs", ["ei"]),
		("cheese", "Käse", "cheese", []),
		("cream", "Sahne", "cream", ["schlagsahne", "heavy cream", "whipping cream", "double cream"]),
		("sour-cream", "Saure Sahne", "sour cream", ["schmand", "sauerrahm"]),
		("creme-fraiche", "Crème fraîche", "crème fraîche", ["creme fraiche"]),
		("yogurt", "Joghurt", "yogurt", ["naturjoghurt", "jogurt", "yoghurt", "plain yogurt"]),
		("quark", "Quark", "quark", ["speisequark", "magerquark"]),
		("cream-cheese", "Frischkäse", "cream cheese", []),
		("parmesan", "Parmesan", "parmesan", ["parmigiano", "parmigiano reggiano"]),
		("mozzarella", "Mozzarella", "mozzarella", []),
		("feta", "Feta", "feta", ["fetakäse", "schafskäse", "feta cheese"]));

	private static CatalogEntry[] MeatAndFish() => In(
		IngredientCategory.MeatFish,
		("chicken", "Hähnchen", "chicken", ["huhn", "hühnchen"]),
		("chicken-breast", "Hähnchenbrust", "chicken breast", ["hähnchenbrustfilet", "hühnerbrust"]),
		("ground-meat", "Hackfleisch", "ground meat", ["hack", "gemischtes hackfleisch", "minced meat", "mince"]),
		("ground-beef", "Rinderhackfleisch", "ground beef", ["rinderhack", "minced beef", "beef mince"]),
		("beef", "Rindfleisch", "beef", []),
		("pork", "Schweinefleisch", "pork", []),
		("bacon", "Speck", "bacon", ["frühstücksspeck"]),
		("ham", "Schinken", "ham", ["kochschinken"]),
		("sausage", "Würstchen", "sausages", ["wurst"]),
		("salmon", "Lachs", "salmon", ["lachsfilet", "salmon fillet"]),
		("tuna", "Thunfisch", "tuna", []),
		("shrimp", "Garnelen", "shrimp", ["garnele", "prawn"]));

	private static CatalogEntry[] Bakery() => In(
		IngredientCategory.Bakery,
		("bread", "Brot", "bread", []),
		("bread-roll", "Brötchen", "bread rolls", ["semmel", "semmeln", "bread roll", "roll"]),
		("toast", "Toastbrot", "toast", ["toast bread", "sandwich bread"]),
		("tortilla", "Tortillas", "tortillas", ["wrap"]));

	private static CatalogEntry[] Beverages() => In(
		IngredientCategory.Beverages,
		("water", "Wasser", "water", ["mineralwasser", "mineral water"]),
		("coffee", "Kaffee", "coffee", []),
		("tea", "Tee", "tea", []),
		("orange-juice", "Orangensaft", "orange juice", []),
		("white-wine", "Weißwein", "white wine", []),
		("red-wine", "Rotwein", "red wine", []),
		("beer", "Bier", "beer", []));

	private static CatalogEntry[] Frozen() => In(
		IngredientCategory.Frozen,
		("frozen-pea", "Tiefkühlerbsen", "frozen peas", ["tk-erbsen"]),
		("frozen-spinach", "Tiefkühlspinat", "frozen spinach", ["tk-spinat"]));

	private static CatalogEntry[] Household() => In(
		IngredientCategory.Household,
		("paper-towel", "Küchenrolle", "paper towels", ["küchenpapier", "kitchen roll", "paper towel"]),
		("toilet-paper", "Toilettenpapier", "toilet paper", ["klopapier"]),
		("dish-soap", "Spülmittel", "dish soap", ["washing-up liquid"]),
		("aluminum-foil", "Alufolie", "aluminum foil", ["aluminium foil", "tin foil"]),
		("baking-paper", "Backpapier", "baking paper", ["parchment paper"]));
}
