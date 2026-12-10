using Meridian.Domain.Entities;

namespace Meridian.Application.Interfaces.Repositories;

/// <summary>LEAD BILLING-TYPE CHANGE (Dec 2026): change history and the in-app
/// notifications sent for it. Shares the request's DbContext, so SaveChangesAsync
/// also saves the allocation rows changed through IEmployeeRepository.</summary>
public interface IAllocationChangeRepository
{
	Task<IReadOnlyList<AllocationChangeLog>> GetForEmployeeAsync(int employeeId, int take, CancellationToken ct = default);
	Task AddLogAsync(AllocationChangeLog log, CancellationToken ct = default);
	Task AddNotificationAsync(Notification notification, CancellationToken ct = default);
	Task SaveChangesAsync(CancellationToken ct = default);
}
