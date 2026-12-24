namespace Meridian.Application.DTOs;

/// <summary>HOLIDAY UPLOAD (Dec 2026): result of a holiday calendar Excel upload.
/// Errors lists the rows to fix; when it has any, nothing was saved.</summary>
public record HolidayImportResultDto(int Imported, IReadOnlyList<string> Errors);
