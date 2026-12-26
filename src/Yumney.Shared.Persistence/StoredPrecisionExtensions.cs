namespace SmartSolutionsLab.Yumney.Shared.Persistence;

public static class StoredPrecisionExtensions
{
	/// <summary>
	/// Cuts a time to the microseconds PostgreSQL keeps. Without it, a computed
	/// row never equals the stored one and is written again every time.
	/// </summary>
	/// <param name="time">The time to store.</param>
	/// <returns>The time as PostgreSQL gives it back.</returns>
	public static DateTime ToStoredPrecision(this DateTime time) => time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMicrosecond));
}
