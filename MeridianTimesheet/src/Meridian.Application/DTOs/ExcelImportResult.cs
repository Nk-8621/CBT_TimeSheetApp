namespace Meridian.Application.DTOs;

/// <summary>Result of importing one week's timesheet from Excel. Rows that
/// don't match real master data are skipped and reported here rather than
/// silently creating new projects/tasks from typos.
/// RE-UPLOAD (Dec 2026): LinesImported = new task lines added; LinesUpdated = task lines
/// already in the week whose hours were replaced with the file's hours.</summary>
public record ExcelImportResult(int LinesImported, IReadOnlyList<string> Errors, int LinesUpdated = 0);