namespace SmartSolutionsLab.Yumney.Shared.Quantities;

/// <summary>
/// The single home of the unit-aware rounding strategy for ingredient quantities.
/// The client mirrors it in <c>client/libs/shared/models/src/lib/quantity-rounding.ts</c>;
/// keep both in lockstep.
///
/// Two operations:
/// <list type="bullet">
/// <item><see cref="RoundScaled"/> — a recipe scaled to other servings. Rounds to the
/// nearest value, half away from zero (the same as JavaScript's <c>Math.round</c>
/// for positive values, never banker's rounding).</item>
/// <item><see cref="RoundUp"/> — the shopping display. Rounds up to the purchase
/// step of the unit. Exact values stay in the ledger; this is display-only.</item>
/// </list>
///
/// Purchase steps (<see cref="PurchaseStep"/>):
/// count units and unknown units → 1; tbsp, tsp, pinch, dash, cup → 0.25;
/// g, mg, ml → 1 below 100, 5 below 1000, else 10; cl → 1; dl → 0.5;
/// kg, l → 0.05 below 1, else 0.1; oz, fl oz → 0.5; lb → 0.25.
///
/// A non-zero amount never rounds to zero.
/// </summary>
public static class QuantityRounder
{
	private const decimal MinimumAmount = 0.01m;

#pragma warning disable SA1311 // editorconfig requires camelCase for private fields
	private static readonly HashSet<string> wholeNumberUnits = new(StringComparer.OrdinalIgnoreCase)
	{
		string.Empty, "piece", "clove", "bunch", "can", "pack", "slice", "sprig", "sheet", "stalk", "drop", "handful",
		"g", "mg", "ml",
	};
#pragma warning restore SA1311

	/// <summary>
	/// Round a quantity up to the next practical purchase amount for its unit.
	/// </summary>
	/// <param name="quantity">The exact calculated quantity.</param>
	/// <param name="unit">The unit key (affects the step).</param>
	/// <returns>The rounded display quantity and the original exact value.</returns>
	public static RoundedQuantity RoundUp(decimal quantity, string? unit)
	{
		if (quantity <= 0) return new RoundedQuantity(quantity, quantity);

		var step = PurchaseStep(quantity, unit);
		var rounded = WithoutTrailingZeros(Math.Ceiling(quantity / step) * step);
		return new RoundedQuantity(rounded, quantity);
	}

	/// <summary>
	/// Round an amount that was scaled to other servings. Whole-number originals
	/// in count units or g / mg / ml stay whole once the result is at least 1;
	/// everything else keeps two decimals, so ¼ tsp or ½ egg survive.
	/// </summary>
	/// <param name="scaled">The scaled, unrounded amount.</param>
	/// <param name="original">The amount as written in the recipe.</param>
	/// <param name="unit">The unit key.</param>
	/// <returns>The rounded amount; never zero for a non-zero input.</returns>
	public static decimal RoundScaled(decimal scaled, decimal original, string? unit)
	{
		if (scaled <= 0) return scaled;

		var keepsWholeNumbers = original % 1 == 0 && scaled >= 1 && wholeNumberUnits.Contains(Normalize(unit));
		var rounded = keepsWholeNumbers
			? Math.Round(scaled, MidpointRounding.AwayFromZero)
			: Math.Round(scaled, 2, MidpointRounding.AwayFromZero);
		return Math.Max(rounded, MinimumAmount);
	}

	/// <summary>The purchase step for an amount in the given unit.</summary>
	/// <param name="quantity">The amount; some units use a coarser step for larger amounts.</param>
	/// <param name="unit">The unit key.</param>
	/// <returns>The step <see cref="RoundUp"/> rounds up to.</returns>
	public static decimal PurchaseStep(decimal quantity, string? unit) => Normalize(unit) switch
	{
		"tbsp" or "tsp" or "pinch" or "dash" or "cup" => 0.25m,
		"g" or "mg" or "ml" => quantity switch
		{
			< 100m => 1m,
			< 1000m => 5m,
			_ => 10m,
		},
		"cl" => 1m,
		"dl" => 0.5m,
		"kg" or "l" => quantity < 1m ? 0.05m : 0.1m,
		"oz" or "fl oz" => 0.5m,
		"lb" => 0.25m,
		_ => 1m,
	};

	private static string Normalize(string? unit) => (unit ?? string.Empty).Trim().ToLowerInvariant();

	private static decimal WithoutTrailingZeros(decimal value) => value / 1.0000000000000000000000000000m;
}
