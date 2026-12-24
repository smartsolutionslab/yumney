namespace SmartSolutionsLab.Yumney.Shopping.Api;

/// <summary>
/// Maps the Shopping module's HTTP endpoints. Split into partial files per
/// concern (lists, items, category, purchases) so each file stays under the 300-line cap.
/// </summary>
public static partial class ShoppingEndpoints
{
	public static IEndpointRouteBuilder MapShoppingEndpoints(this IEndpointRouteBuilder app)
	{
		var group = app.MapGroup("/shopping-lists").WithTags("Shopping");
		MapListEndpoints(group);
		MapItemEndpoints(group);
		MapCategoryEndpoints(group);
		MapPurchaseEndpoints(group);

		return app;
	}
}
