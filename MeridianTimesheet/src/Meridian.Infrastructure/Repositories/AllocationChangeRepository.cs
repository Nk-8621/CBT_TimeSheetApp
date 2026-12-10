using Meridian.Application.Interfaces.Repositories;
using Meridian.Domain.Entities;
using Meridian.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Meridian.Infrastructure.Repositories;

/// <summary>LEAD BILLING-TYPE CHANGE (Dec 2026).</summary>
public class AllocationChangeRepository(MeridianDbContext db) : IAllocationChangeRepository
{
	public async Task<IReadOnlyList<AllocationChangeLog>> GetForEmployeeAsync(int employeeId, int take, CancellationToken ct = default) =>
		await db.AllocationChangeLogs.AsNoTracking()
			.Include(l => l.Project)
			.Include(l => l.ChangedBy)
			.Where(l => l.EmployeeId == employeeId)
			.OrderByDescending(l => l.ChangedAt)
			.Take(take)
			.ToListAsync(ct);

	public async Task AddLogAsync(AllocationChangeLog log, CancellationToken ct = default) =>
		await db.AllocationChangeLogs.AddAsync(log, ct);

	public async Task AddNotificationAsync(Notification notification, CancellationToken ct = default) =>
		await db.Set<Notification>().AddAsync(notification, ct);

	public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
