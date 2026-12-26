namespace SmartSolutionsLab.Yumney.Shared.Persistence;

/// <summary>A read-model row that remembers when the projection last changed it.</summary>
public interface ITimestampedRow
{
	DateTime LastUpdated { get; set; }
}
