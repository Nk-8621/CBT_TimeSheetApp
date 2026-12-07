namespace Meridian.Domain.Entities;

/// <summary>EFFECTIVE HOURS (Dec 2026): one Keka file uploaded by an admin
/// on Master Data > Effective Hours.</summary>
public class EffectiveHoursUpload
{
    public int EffectiveHoursUploadId { get; set; }
    public required string FileName { get; set; }

    /// <summary>First and last date found in the file.</summary>
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }

    public int RowCount { get; set; }
    public int UploadedByEmployeeId { get; set; }
    public DateTime UploadedAt { get; set; }

    public Employee? UploadedBy { get; set; }
}

/// <summary>EFFECTIVE HOURS (Dec 2026): Keka effective hours for one
/// employee on one day. A newer upload for the same day replaces it.</summary>
public class EmployeeEffectiveHours
{
    public int EmployeeEffectiveHoursId { get; set; }
    public int EmployeeId { get; set; }
    public DateOnly WorkDate { get; set; }
    public decimal Hours { get; set; }
    public int EffectiveHoursUploadId { get; set; }

    public Employee? Employee { get; set; }
    public EffectiveHoursUpload? Upload { get; set; }
}
