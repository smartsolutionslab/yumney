namespace SmartSolutionsLab.Yumney.Shared.Web;

/// <summary>
/// A per-key limit for a rate-limit policy: <paramref name="PermitLimit"/> requests per <paramref name="Window"/>.
/// </summary>
/// <param name="Policy">Policy name, used in the fallback warning.</param>
/// <param name="PermitLimit">Requests allowed per window.</param>
/// <param name="Window">Window length.</param>
public sealed record RateLimitRule(string Policy, int PermitLimit, TimeSpan Window);
