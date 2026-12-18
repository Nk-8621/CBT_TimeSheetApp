using Meridian.Domain.Entities;

namespace Meridian.Application.Interfaces.Repositories;

public interface IEmployeeRepository
{
    Task<Employee?> GetByCodeAsync(string employeeCode, CancellationToken ct = default);
    Task<Employee?> GetByIdAsync(int employeeId, CancellationToken ct = default);
    Task<Employee?> GetByEntraObjectIdAsync(Guid entraObjectId, CancellationToken ct = default);
    Task<IReadOnlyList<Employee>> GetDirectReportsAsync(int managerEmployeeId, CancellationToken ct = default);
    Task<IReadOnlyList<Employee>> GetAllAsync(CancellationToken ct = default);
    Task<bool> HasRoleAsync(int employeeId, string roleCode, CancellationToken ct = default);
	Task SaveChangesAsync(CancellationToken ct = default);
	Task<Employee?> GetByCodeOrEmailAsync(string identifier, CancellationToken ct = default);
	Task AddAsync(Employee employee, CancellationToken ct = default);

	// ---- Project allocation (which Projects this Employee is actually working on) ----
	Task<IReadOnlyList<EmployeeProjectAllocation>> GetProjectAllocationsAsync(int employeeId, CancellationToken ct = default);
	Task AddProjectAllocationAsync(EmployeeProjectAllocation allocation, CancellationToken ct = default);
	void RemoveProjectAllocations(IEnumerable<EmployeeProjectAllocation> allocations);

	/// <summary>RESOURCE UTILISATION HISTORY (Dec 2026): the loaded month-wise billing types for a year.</summary>
	Task<IReadOnlyList<MonthlyBillingStatus>> GetMonthlyBillingStatusesAsync(int year, CancellationToken ct = default);
}
