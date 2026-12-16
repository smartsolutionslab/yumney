namespace SmartSolutionsLab.Yumney.Shopping.Application.DTOs;

/// <summary>Display names of a food per UI language; the client picks the active one.</summary>
public sealed record FoodNamesDto(string German, string English);
