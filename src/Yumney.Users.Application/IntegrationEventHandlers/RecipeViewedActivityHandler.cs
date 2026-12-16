using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Contracts;
using SmartSolutionsLab.Yumney.Users.Domain.UserActivity;

namespace SmartSolutionsLab.Yumney.Users.Application.IntegrationEventHandlers;

/// <summary>
/// Records a "recipe viewed" entry. The Recipes module already debounces
/// view events with a 5-minute window per (user, recipe), so this handler
/// stays naive and just persists what arrives.
/// </summary>
/// <param name="activities">Repository of the user's recipe activity.</param>
public sealed class RecipeViewedActivityHandler(IUserActivityRepository activities)
	: IIntegrationEventHandler<RecipeViewedIntegrationEvent>
{
	public async Task HandleAsync(RecipeViewedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
	{
		var entry = UserActivity.Record(
			OwnerIdentifier.From(integrationEvent.OwnerId),
			ActivityType.RecipeViewed,
			RecipeIdentifierSnapshot.From(integrationEvent.RecipeIdentifier),
			RecipeTitleSnapshot.From(integrationEvent.RecipeTitle));
		await activities.AddAsync(entry, cancellationToken);
	}
}
