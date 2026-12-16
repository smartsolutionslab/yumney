using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartSolutionsLab.Yumney.MealPlan.Client;
using SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;
using SmartSolutionsLab.Yumney.Recipes.Domain.Recipe;
using SmartSolutionsLab.Yumney.Recipes.Domain.RecipeFavorite;
using SmartSolutionsLab.Yumney.Recipes.Infrastructure.ExternalServices;
using SmartSolutionsLab.Yumney.Recipes.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.Recipes.Infrastructure.Services;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Wolverine;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Client;
using SmartSolutionsLab.Yumney.Users.Client;

namespace SmartSolutionsLab.Yumney.Recipes.Infrastructure;

public static class RecipesInfrastructureServiceCollectionExtensions
{
	public static IServiceCollection AddRecipesInfrastructure(this IServiceCollection services, IConfiguration configuration)
	{
		services.AddYumneyNpgsqlDbContextWithOutbox<RecipesDbContext>(
			configuration,
			"recipesdb",
			"__RecipesMigrationsHistory",
			"wolverine_recipes",
			typeof(DomainEventDispatchInterceptor));

		// State-based handlers stage cross-module integration events on the typed
		// outbox (last AddScoped<IEventBus> wins, so this overrides the default
		// WolverineEventBus from AddYumneyDefaults). RecipesUnitOfWork.SaveChangesAsync
		// calls outbox.FlushOutgoingMessagesAsync after persisting the entity changes,
		// which is what actually delivers the staged messages — without the flush
		// they sit in the outbox table waiting on the polling relay.
		services
			.AddScoped<IEventBus, WolverineOutboxEventBus<RecipesDbContext>>()
			.AddScoped<RecipesUnitOfWork>()
			.AddScoped<IRecipesUnitOfWork>(sp => sp.GetRequiredService<RecipesUnitOfWork>())
			.AddScoped<IRecipeRepository>(sp => sp.GetRequiredService<RecipesUnitOfWork>().Recipes)
			.AddScoped<IRecipeFavoriteRepository>(sp => sp.GetRequiredService<RecipesUnitOfWork>().Favorites)
			.AddScoped<IRecipesUserDataPurger, RecipesUserDataPurger>()
			.AddScoped<IIngredientBalanceProvider, HttpIngredientBalanceProvider>()
			.AddScoped<IDietaryProfileProvider, HttpDietaryProfileProvider>()
			.AddScoped<IWeeklyPlanLookup, HttpWeeklyPlanLookup>()
			.AddScoped<IMealPlanScheduler, HttpMealPlanScheduler>()
			.AddScoped<IMealConfirmation, HttpMealConfirmation>()
			.AddScoped<IShoppingListLookup, HttpShoppingListLookup>()
			.AddScoped<IShoppingListCreator, HttpShoppingListCreator>()
			.AddScoped<IShoppingListItemAdder, HttpShoppingListItemAdder>()
			.AddScoped<IShoppingListItemRemover, HttpShoppingListItemRemover>()
			.AddScoped<IMealSlotSwapper, HttpMealSlotSwapper>()
			.AddScoped<IMealSlotClearer, HttpMealSlotClearer>()
			.AddScoped<IRecipeViewTracker, CachedRecipeViewTracker>()
			.AddShoppingClient()
			.AddUsersClient()
			.AddMealPlanClient()
			.AddHealthChecks()
			.AddDbContextCheck<RecipesDbContext>("recipesdb", tags: ["ready"]);

		return services;
	}
}
