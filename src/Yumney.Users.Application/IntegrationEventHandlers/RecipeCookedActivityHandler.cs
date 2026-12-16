using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Contracts;
using SmartSolutionsLab.Yumney.Users.Domain.UserActivity;

namespace SmartSolutionsLab.Yumney.Users.Application.IntegrationEventHandlers;

/// <summary>
/// Records a "recipe cooked" entry. Each completion is a discrete event so
/// the cook count derives directly from the count of these activity rows.
/// </summary>
/// <param name="activities">Repository of the user's recipe activity.</param>
public sealed class RecipeCookedActivityHandler(IUserActivityRepository activities)
	: IIntegrationEventHandler<RecipeCookedIntegrationEvent>
{
	public async Task HandleAsync(RecipeCookedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
	{
		var entry = UserActivity.Record(
			OwnerIdentifier.From(integrationEvent.OwnerId),
			ActivityType.RecipeCooked,
			RecipeIdentifierSnapshot.From(integrationEvent.RecipeIdentifier),
			RecipeTitleSnapshot.From(integrationEvent.RecipeTitle));
		await activities.AddAsync(entry, cancellationToken);
	}
}
