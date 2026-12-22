using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartSolutionsLab.Yumney.MealPlan.Application.Interfaces;
using SmartSolutionsLab.Yumney.MealPlan.Domain.WeeklyPlan;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.ExternalServices;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.EventStore;
using SmartSolutionsLab.Yumney.MealPlan.Infrastructure.Persistence.ReadModel;
using SmartSolutionsLab.Yumney.Recipes.Client;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Wolverine;
using SmartSolutionsLab.Yumney.Shared.Persistence;
using SmartSolutionsLab.Yumney.Shopping.Client;
using SmartSolutionsLab.Yumney.Users.Client;

namespace SmartSolutionsLab.Yumney.MealPlan.Infrastructure;

public static class MealPlanInfrastructureServiceCollectionExtensions
{
	public static IServiceCollection AddMealPlanInfrastructure(this IServiceCollection services, IConfiguration configuration)
	{
		services.TryAddSingleton(TimeProvider.System);

		services.AddYumneyNpgsqlDbContextWithOutbox<MealPlanDbContext>(
			configuration,
			"mealplandb",
			"__MealPlanMigrationsHistory",
			"wolverine_mealplan");
		services.AddYumneyNpgsqlDbContext<MealPlanReadDbContext>(
			configuration,
			"mealplandb",
			"__MealPlanMigrationsHistory",
			typeof(QueryCountingInterceptor));

		services
			.AddScoped<IMealPlanEventStore, MealPlanEventStore>()
			.AddScoped<IMealPlanReadModelRepository, MealPlanReadModelRepository>()
			.AddScoped<IMealPlanUserDataPurger, MealPlanUserDataPurger>()
			.AddBusEventHandlersFromAssemblyContaining<MealPlanProjectionHandler>();

		services
			.AddScoped<IRecipeIngredientLookup, HttpRecipeIngredientLookup>()
			.AddScoped<IShoppingListWriter, HttpShoppingListWriter>()
			.AddScoped<IStaplesProvider, HttpStaplesProvider>()
			.AddScoped<IRecipeCatalogProvider, HttpRecipeCatalogProvider>()
			.AddScoped<IDietaryProfileProvider, HttpDietaryProfileProvider>()
			.AddScoped<IRecipeTagsLookup, HttpRecipeTagsLookup>()
			.AddRecipesClient()
			.AddShoppingClient()
			.AddUsersClient()
			.AddHealthChecks()
			.AddDbContextCheck<MealPlanDbContext>("mealplandb", tags: ["ready"]);

		return services;
	}
}
