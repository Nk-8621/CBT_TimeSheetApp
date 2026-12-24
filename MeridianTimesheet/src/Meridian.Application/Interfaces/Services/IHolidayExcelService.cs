using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>HOLIDAY UPLOAD (Dec 2026): Master Data -> Holiday Calendar - the Excel
/// template and the bulk upload (Admin only).</summary>
public interface IHolidayExcelService
{
	Task<byte[]> GenerateTemplateAsync(CancellationToken ct = default);
	Task<HolidayImportResultDto> ImportAsync(Stream file, CancellationToken ct = default);
}
