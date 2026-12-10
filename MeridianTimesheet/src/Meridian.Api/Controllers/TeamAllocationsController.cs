using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

/// <summary>LEAD BILLING-TYPE CHANGE (Dec 2026): Team Compliance > Projects.
/// GET api/team-allocations/access           -> may the caller use it at all
/// GET api/team-allocations/{employeeCode}   -> the employee's projects + recent changes
/// PUT api/team-allocations/{employeeCode}   -> body { changes: [{projectId, classification, billingCategory}], reason }
/// Admins: any employee. Leads in Common/AllocationEditAccess.cs: own direct reports only.</summary>
[ApiController]
[Route("api/team-allocations")]
[Authorize]
public class TeamAllocationsController(ITeamAllocationService service, ICurrentUserService currentUser)
	: MeridianControllerBase(currentUser)
{
	[HttpGet("access")]
	public async Task<IActionResult> GetAccess(CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		return Ok(await service.GetAccessAsync(CurrentUser.EmployeeCode, CurrentUser.IsAdmin, ct));
	}

	[HttpGet("{employeeCode}")]
	public async Task<IActionResult> Get(string employeeCode, CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		try { return Ok(await service.GetAsync(CurrentUser.EmployeeCode, CurrentUser.IsAdmin, employeeCode, ct)); }
		catch (UnauthorizedAccessException) { return Forbid(); }
	}

	[HttpPut("{employeeCode}")]
	public async Task<IActionResult> Update(string employeeCode, [FromBody] TeamAllocationUpdateRequestDto request, CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		try { return Ok(new { changed = await service.UpdateAsync(CurrentUser.EmployeeCode, CurrentUser.IsAdmin, employeeCode, request, ct) }); }
		catch (UnauthorizedAccessException) { return Forbid(); }
	}
}
