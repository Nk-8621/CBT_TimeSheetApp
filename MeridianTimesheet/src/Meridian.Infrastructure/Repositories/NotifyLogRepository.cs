using Meridian.Application.Interfaces.Repositories;
using Meridian.Domain.Entities;
using Meridian.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Meridian.Infrastructure.Repositories;

/// <summary>LAST NOTIFIED (Dec 2026).</summary>
public class NotifyLogRepository(MeridianDbContext db) : INotifyLogRepository
{
	public async Task<IReadOnlyList<NotifyLog>> GetForWeekAsync(string kind, DateOnly weekStart, CancellationToken ct = default) =>
		await db.NotifyLogs.AsNoTracking()
			.Include(l => l.Employee)
			.Where(l => l.Kind == kind && l.WeekStart == weekStart)
			.OrderByDescending(l => l.SentAt)
			.ToListAsync(ct);

	public Task AddRangeAsync(IEnumerable<NotifyLog> logs, CancellationToken ct = default) => db.NotifyLogs.AddRangeAsync(logs, ct);

	public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
