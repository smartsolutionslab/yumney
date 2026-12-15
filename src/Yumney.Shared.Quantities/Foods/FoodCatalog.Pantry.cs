namespace SmartSolutionsLab.Yumney.Shared.Quantities.Foods;

#pragma warning disable SA1601
public static partial class FoodCatalog
#pragma warning restore SA1601
{
	private static CatalogEntry[] Pantry() => In(
		IngredientCategory.Pantry,
		("flour", "Mehl", "flour", ["weizenmehl", "wheat flour", "all-purpose flour", "plain flour"]),
		("sugar", "Zucker", "sugar", ["white sugar", "granulated sugar"]),
		("brown-sugar", "Brauner Zucker", "brown sugar", []),
		("powdered-sugar", "Puderzucker", "powdered sugar", ["icing sugar"]),
		("vanilla-sugar", "Vanillezucker", "vanilla sugar", []),
		("olive-oil", "Olivenöl", "olive oil", ["natives olivenöl", "extra virgin olive oil"]),
		("vegetable-oil", "Pflanzenöl", "vegetable oil", ["öl", "speiseöl", "sonnenblumenöl", "rapsöl", "oil", "cooking oil", "sunflower oil", "canola oil"]),
		("vinegar", "Essig", "vinegar", []),
		("balsamic-vinegar", "Balsamico", "balsamic vinegar", ["balsamicoessig", "balsamico-essig", "aceto balsamico"]),
		("soy-sauce", "Sojasauce", "soy sauce", ["sojasoße"]),
		("rice", "Reis", "rice", []),
		("pasta", "Nudeln", "pasta", ["nudel", "teigwaren"]),
		("spaghetti", "Spaghetti", "spaghetti", []),
		("tomato-paste", "Tomatenmark", "tomato paste", ["tomato puree"]),
		("canned-tomato", "Dosentomaten", "canned tomatoes", ["gehackte tomaten", "tomaten aus der dose", "chopped tomatoes", "canned tomato"]),
		("passata", "Passierte Tomaten", "tomato passata", ["passata"]),
		("vegetable-stock", "Gemüsebrühe", "vegetable stock", ["gemüsefond", "vegetable broth"]),
		("chicken-stock", "Hühnerbrühe", "chicken stock", ["hühnerfond", "geflügelbrühe", "chicken broth"]),
		("honey", "Honig", "honey", []),
		("maple-syrup", "Ahornsirup", "maple syrup", []),
		("mustard", "Senf", "mustard", []),
		("ketchup", "Ketchup", "ketchup", []),
		("mayonnaise", "Mayonnaise", "mayonnaise", ["mayo"]),
		("baking-powder", "Backpulver", "baking powder", []),
		("baking-soda", "Natron", "baking soda", ["bicarbonate of soda"]),
		("yeast", "Hefe", "yeast", ["trockenhefe", "dry yeast"]),
		("cornstarch", "Speisestärke", "cornstarch", ["stärke", "maisstärke", "corn starch", "cornflour"]),
		("breadcrumbs", "Semmelbrösel", "breadcrumbs", ["paniermehl", "bread crumbs"]),
		("oats", "Haferflocken", "oats", ["rolled oats"]),
		("lentil", "Linsen", "lentils", ["linse"]),
		("chickpea", "Kichererbsen", "chickpeas", ["kichererbse", "garbanzo beans"]),
		("kidney-bean", "Kidneybohnen", "kidney beans", ["kidneybohne", "kidney bean"]),
		("coconut-milk", "Kokosmilch", "coconut milk", []),
		("peanut-butter", "Erdnussbutter", "peanut butter", []),
		("almond", "Mandeln", "almonds", ["mandel"]),
		("walnut", "Walnüsse", "walnuts", ["walnuss"]),
		("chocolate", "Schokolade", "chocolate", []),
		("cocoa", "Kakao", "cocoa", ["kakaopulver", "cocoa powder"]));

	private static CatalogEntry[] Spices() => In(
		IngredientCategory.Spices,
		("salt", "Salz", "salt", ["meersalz", "speisesalz", "sea salt", "table salt"]),
		("black-pepper", "Pfeffer", "pepper", ["schwarzer pfeffer", "black pepper"]),
		("paprika-powder", "Paprikapulver", "paprika powder", ["paprika edelsüß", "sweet paprika"]),
		("chili-flakes", "Chiliflocken", "chili flakes", ["red pepper flakes"]),
		("curry-powder", "Currypulver", "curry powder", ["curry"]),
		("cumin", "Kreuzkümmel", "cumin", []),
		("turmeric", "Kurkuma", "turmeric", []),
		("cinnamon", "Zimt", "cinnamon", []),
		("nutmeg", "Muskatnuss", "nutmeg", ["muskat"]),
		("oregano", "Oregano", "oregano", []),
		("thyme", "Thymian", "thyme", []),
		("rosemary", "Rosmarin", "rosemary", []),
		("bay-leaf", "Lorbeerblätter", "bay leaves", ["lorbeerblatt", "lorbeer", "bay leaf"]),
		("vanilla", "Vanille", "vanilla", ["vanilleextrakt", "vanilla extract"]));
}
