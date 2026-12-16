using Microsoft.Extensions.DependencyInjection;
using SmartSolutionsLab.Yumney.Shared.CQRS;
using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shopping.Application.Commands.Handlers;
using SmartSolutionsLab.Yumney.Shopping.Application.Foods;
using SmartSolutionsLab.Yumney.Shopping.Application.Interfaces;

namespace SmartSolutionsLab.Yumney.Shopping.Application;

public static class ShoppingApplicationServiceCollectionExtensions
{
	public static IServiceCollection AddShoppingApplication(this IServiceCollection services)
	{
		services.AddHandlersFromAssemblyContaining<CreateShoppingListCommandHandler>();
		services.AddBusEventHandlersFromAssemblyContaining<CreateShoppingListCommandHandler>();
		services.AddScoped<IFoodResolver, FoodResolver>();

		return services;
	}
}
