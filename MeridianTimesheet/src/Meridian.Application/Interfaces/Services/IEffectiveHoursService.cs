using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>EFFECTIVE HOURS (Dec 2026): Keka effective hours (uploaded by
/// an admin from HR's Excel) next to the hours logged in timesheets.</summary>
public interface IEffectiveHoursService
{
	Task<EffectiveHoursReportDto> GetAsync(DateOnly from, DateOnly to, int? departmentId, CancellationToken ct = default);

	Task<EffectiveHoursImportResultDto> ImportAsync(Stream excelFile, string fileName, string uploadedByEmployeeCode, CancellationToken ct = default);
}
