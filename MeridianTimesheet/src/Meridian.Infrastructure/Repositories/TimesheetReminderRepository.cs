using Meridian.Application.Interfaces.Repositories;
using Meridian.Domain.Entities;
using Meridian.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Meridian.Infrastructure.Repositories;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026).</summary>
public class TimesheetReminderRepository(MeridianDbContext db) : ITimesheetReminderRepository
{
	public async Task<HashSet<int>> GetRemindedEmployeeIdsAsync(DateOnly forDate, CancellationToken ct = default) =>
		(await db.TimesheetReminderLogs
			.Where(r => r.ForDate == forDate)
			.Select(r => r.EmployeeId)
			.ToListAsync(ct))
		.ToHashSet();

	public async Task AddAsync(TimesheetReminderLog log, CancellationToken ct = default) =>
		await db.TimesheetReminderLogs.AddAsync(log, ct);

	public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
