using SmartSolutionsLab.Yumney.Shared.Events;
using SmartSolutionsLab.Yumney.Shared.Events.Contracts;
using SmartSolutionsLab.Yumney.Users.Domain.UserActivity;

namespace SmartSolutionsLab.Yumney.Users.Application.IntegrationEventHandlers;

/// <summary>
/// Records a "recipe imported" entry in the user's activity log (US-121).
/// </summary>
/// <param name="activities">Repository of the user's recipe activity.</param>
public sealed class RecipeImportedActivityHandler(IUserActivityRepository activities)
	: IIntegrationEventHandler<RecipeImportedIntegrationEvent>
{
	public async Task HandleAsync(RecipeImportedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
	{
		var entry = UserActivity.Record(
			OwnerIdentifier.From(integrationEvent.OwnerId),
			ActivityType.RecipeImported,
			RecipeIdentifierSnapshot.From(integrationEvent.RecipeIdentifier),
			RecipeTitleSnapshot.From(integrationEvent.RecipeTitle));
		await activities.AddAsync(entry, cancellationToken);
	}
}
