using Meridian.Domain.Entities;

namespace Meridian.Application.Interfaces.Repositories;

/// <summary>LAST NOTIFIED (Dec 2026).</summary>
public interface INotifyLogRepository
{
	/// <summary>All emails of this kind for this week (with the recipient loaded), newest first.</summary>
	Task<IReadOnlyList<NotifyLog>> GetForWeekAsync(string kind, DateOnly weekStart, CancellationToken ct = default);
	Task AddRangeAsync(IEnumerable<NotifyLog> logs, CancellationToken ct = default);
	Task SaveChangesAsync(CancellationToken ct = default);
}
