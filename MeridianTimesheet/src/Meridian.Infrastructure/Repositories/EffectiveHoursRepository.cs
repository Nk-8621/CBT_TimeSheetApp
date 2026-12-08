using Meridian.Application.Interfaces.Repositories;
using Meridian.Domain.Entities;
using Meridian.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Meridian.Infrastructure.Repositories;

/// <summary>EFFECTIVE HOURS (Dec 2026).</summary>
public class EffectiveHoursRepository(MeridianDbContext db) : IEffectiveHoursRepository
{
	public async Task<IReadOnlyList<EmployeeEffectiveHours>> GetForRangeAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
		await db.EffectiveHoursRows.AsNoTracking()
			.Where(h => h.WorkDate >= from && h.WorkDate <= to)
			.ToListAsync(ct);

	public async Task<IReadOnlyList<EffectiveHoursUpload>> GetUploadsOverlappingAsync(DateOnly from, DateOnly to, CancellationToken ct = default) =>
		await db.EffectiveHoursUploads.AsNoTracking()
			.Include(u => u.UploadedBy)
			.Where(u => u.FromDate <= to && u.ToDate >= from)
			.OrderByDescending(u => u.UploadedAt)
			.ToListAsync(ct);

	public async Task<IReadOnlyList<EffectiveHoursUpload>> GetRecentUploadsAsync(int take, CancellationToken ct = default) =>
		await db.EffectiveHoursUploads.AsNoTracking()
			.Include(u => u.UploadedBy)
			.OrderByDescending(u => u.UploadedAt)
			.Take(take)
			.ToListAsync(ct);

	public async Task SaveUploadAsync(EffectiveHoursUpload upload, IReadOnlyList<EmployeeEffectiveHours> rows, CancellationToken ct = default)
	{
		await using var tx = await db.Database.BeginTransactionAsync(ct);

		db.EffectiveHoursUploads.Add(upload);
		await db.SaveChangesAsync(ct);

		// Replace what is already stored for the same employees and days.
		var employeeIds = rows.Select(r => r.EmployeeId).Distinct().ToList();
		var keys = rows.Select(r => (r.EmployeeId, r.WorkDate)).ToHashSet();
		var existing = (await db.EffectiveHoursRows
				.Where(h => employeeIds.Contains(h.EmployeeId) && h.WorkDate >= upload.FromDate && h.WorkDate <= upload.ToDate)
				.ToListAsync(ct))
			.Where(h => keys.Contains((h.EmployeeId, h.WorkDate)))
			.ToList();
		db.EffectiveHoursRows.RemoveRange(existing);
		await db.SaveChangesAsync(ct);

		foreach (var row in rows) row.EffectiveHoursUploadId = upload.EffectiveHoursUploadId;
		db.EffectiveHoursRows.AddRange(rows);
		await db.SaveChangesAsync(ct);

		await tx.CommitAsync(ct);
	}
}
