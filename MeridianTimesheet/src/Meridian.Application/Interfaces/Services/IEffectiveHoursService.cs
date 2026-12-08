using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>EFFECTIVE HOURS (Dec 2026): Keka effective hours (uploaded by
/// an admin from HR's Excel) next to the hours logged in timesheets.</summary>
public interface IEffectiveHoursService
{
	Task<EffectiveHoursReportDto> GetAsync(DateOnly from, DateOnly to, int? departmentId, CancellationToken ct = default);

	/// <summary>Weekly upload: rows dated outside weekStart..weekStart+6 are skipped.</summary>
	Task<EffectiveHoursImportResultDto> ImportAsync(Stream excelFile, string fileName, string uploadedByEmployeeCode, DateOnly weekStart, CancellationToken ct = default);

	/// <summary>The last few uploads (upload history).</summary>
	Task<IReadOnlyList<EffectiveHoursUploadInfoDto>> GetRecentUploadsAsync(int take, CancellationToken ct = default);

	/// <summary>The blank Excel template HR fills in.</summary>
	byte[] BuildTemplate();
}
