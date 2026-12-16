using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Contracts;
using SmartSolutionsLab.Yumney.Users.Domain.UserActivity;

namespace SmartSolutionsLab.Yumney.Users.Application.IntegrationEventHandlers;

/// <summary>
/// Records a "recipe deleted" entry. The recipe title is no longer available
/// here (the published event carries only the identifier), so the activity
/// row stores the identifier with a null title — UI shows "Deleted recipe".
/// </summary>
/// <param name="activities">Repository of the user's recipe activity.</param>
public sealed class RecipeDeletedActivityHandler(IUserActivityRepository activities)
	: IIntegrationEventHandler<RecipeDeletedIntegrationEvent>
{
	public async Task HandleAsync(RecipeDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
	{
		var entry = UserActivity.Record(
			OwnerIdentifier.From(integrationEvent.OwnerId),
			ActivityType.RecipeDeleted,
			RecipeIdentifierSnapshot.From(integrationEvent.RecipeIdentifier));
		await activities.AddAsync(entry, cancellationToken);
	}
}
