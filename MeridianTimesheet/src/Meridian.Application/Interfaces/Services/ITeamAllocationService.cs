using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>LEAD BILLING-TYPE CHANGE (Dec 2026).</summary>
public interface ITeamAllocationService
{
	Task<TeamAllocationAccessDto> GetAccessAsync(string callerCode, bool callerIsAdmin, CancellationToken ct = default);
	Task<TeamAllocationsDto> GetAsync(string callerCode, bool callerIsAdmin, string employeeCode, CancellationToken ct = default);
	/// <returns>How many allocations actually changed.</returns>
	Task<int> UpdateAsync(string callerCode, bool callerIsAdmin, string employeeCode, TeamAllocationUpdateRequestDto request, CancellationToken ct = default);
}
