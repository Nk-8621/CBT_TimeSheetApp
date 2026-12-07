namespace Meridian.Application.DTOs;

/// <summary>EFFECTIVE HOURS (Dec 2026): Master Data > Effective Hours.
/// EffectiveHours is null when no Keka data was uploaded for that person
/// in the chosen dates (the screen shows "–").</summary>
public record EffectiveHoursRowDto(
	string EmployeeCode,
	string FullName,
	string Designation,
	string DepartmentName,
	decimal TimesheetHours,
	decimal? EffectiveHours);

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
