namespace SmartSolutionsLab.Yumney.Recipes.Application.Interfaces;

/// <summary>Consumer-defined contract for swapping two meal slots in the weekly plan.</summary>
public interface IMealSlotSwapper
{
	/// <summary>Swap the meals planned for two days within the same week.</summary>
	/// <param name="request">Year, week, source / target days, meal type.</param>
	/// <param name="cancellationToken">Cancellation propagated to the call.</param>
	/// <returns>True on success, false if the upstream rejected the request.</returns>
	Task<bool> SwapAsync(SwapMealSlotsRequest request, CancellationToken cancellationToken = default);
}
