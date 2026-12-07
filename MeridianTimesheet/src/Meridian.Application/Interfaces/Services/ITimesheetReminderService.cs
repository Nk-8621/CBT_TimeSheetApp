using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026): emails every employee who
/// fills a timesheet and logged 0 hours on a working day.</summary>
public interface ITimesheetReminderService
{
	/// <param name="forDate">The day to check (normally yesterday).</param>
	/// <param name="preview">True = only list who would get the email; nothing is sent or saved.</param>
	Task<TimesheetReminderResultDto> RunAsync(DateOnly forDate, bool preview, CancellationToken ct = default);
}
