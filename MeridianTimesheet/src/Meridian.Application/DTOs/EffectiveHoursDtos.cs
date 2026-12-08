namespace Meridian.Application.DTOs;

/// <summary>EFFECTIVE HOURS (Dec 2026): Master Data > Effective Hours.
/// One row per active employee, with every day of the chosen range.</summary>
public record EffectiveHoursRowDto(
	string EmployeeCode,
	string FullName,
	string Designation,
	string DepartmentName,
	IReadOnlyList<EffectiveHoursDayDto> Days);

/// <summary>EffectiveHours is null when there is no Keka row for that person
/// on that day. The screen compares only days that have Keka data.
/// DayType (Dec 2026): the day as the timesheet sees it - W, WFH, OD, L (leave),
/// LH (half-day leave), H (holiday), O (week-off) - so leave days show even with 0 hours.</summary>
public record EffectiveHoursDayDto(DateOnly Date, decimal? EffectiveHours, decimal TimesheetHours, string DayType = "W");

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
