namespace SmartSolutionsLab.Yumney.Users.Client;

public sealed record DietaryProfilePayload(string? DietaryType, IReadOnlyList<string>? Restrictions);
