namespace Meridian.Application.DTOs;

/// <summary>EFFECTIVE HOURS (Dec 2026): Insights > Effective Hours. One row per
/// active employee. EffectiveHours = the week's Keka total from HR's file
/// (null = not uploaded for this person); Days = every day with its timesheet
/// hours and day type.</summary>
public record EffectiveHoursRowDto(
	string EmployeeCode,
	string FullName,
	string Designation,
	string DepartmentName,
	decimal? EffectiveHours,
	IReadOnlyList<EffectiveHoursDayDto> Days);

/// <summary>DayType: W, WFH, OD, L (leave), LH (half-day leave), H (holiday),
/// O (week-off) - the day as the timesheet sees it.
/// CapacityHours: hours the timesheet needs that day (null if not known).</summary>
public record EffectiveHoursDayDto(DateOnly Date, decimal TimesheetHours, string DayType = "W", decimal? CapacityHours = null);

public record EffectiveHoursUploadInfoDto(string FileName, DateOnly FromDate, DateOnly ToDate, int RowCount, string UploadedBy, DateTime UploadedAt);

public record EffectiveHoursReportDto(
	DateOnly From,
	DateOnly To,
	IReadOnlyList<EffectiveHoursUploadInfoDto> Uploads,
	IReadOnlyList<EffectiveHoursRowDto> Rows);

public record EffectiveHoursImportResultDto(
	int RowsImported,
	DateOnly? FromDate,
	DateOnly? ToDate,
	IReadOnlyList<string> Errors);
