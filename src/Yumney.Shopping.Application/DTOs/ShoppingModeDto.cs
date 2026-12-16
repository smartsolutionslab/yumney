namespace SmartSolutionsLab.Yumney.Shopping.Application.DTOs;

/// <summary>Whether the user is out shopping right now, and how many items were added since they started.</summary>
public sealed record ShoppingModeDto(bool IsActive, DateTime? StartedAt, int PendingChangesCount);
