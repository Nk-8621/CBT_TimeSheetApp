using Meridian.Domain.Entities;

namespace Meridian.Application.Interfaces.Repositories;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026).</summary>
public interface ITimesheetReminderRepository
{
	/// <summary>Employees already reminded for this day.</summary>
	Task<HashSet<int>> GetRemindedEmployeeIdsAsync(DateOnly forDate, CancellationToken ct = default);
	Task AddAsync(TimesheetReminderLog log, CancellationToken ct = default);
	Task SaveChangesAsync(CancellationToken ct = default);
}
