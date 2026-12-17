using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

[ApiController]
[Route("api/approvals")]
[Authorize]
public class ApprovalsController(IWeekApprovalService approvalService, ICurrentUserService currentUser, IEmployeeService employeeService, IWeekApprovalService weekApprovalService)
	: MeridianControllerBase(currentUser)
{
	[HttpGet("validate/{employeeCode}/{weekStart}")]
	public async Task<IActionResult> Validate(string employeeCode, DateOnly weekStart, CancellationToken ct)
	{
		if (EnsureSelfOrAdmin(employeeCode) is IActionResult denied) return denied;
		return Ok(await approvalService.ValidateForSubmissionAsync(employeeCode, weekStart, ct));
	}

	[HttpPost("{employeeCode}/{weekStart}/submit")]
	public async Task<IActionResult> Submit(string employeeCode, DateOnly weekStart, CancellationToken ct)
	{
		if (EnsureSelfOrAdmin(employeeCode) is IActionResult denied) return denied;
		return Ok(await approvalService.SubmitAsync(employeeCode, weekStart, ct));
	}

	[HttpPost("{employeeCode}/{weekStart}/recall")]
	public async Task<IActionResult> Recall(string employeeCode, DateOnly weekStart, CancellationToken ct)
	{
		if (EnsureSelfOrAdmin(employeeCode) is IActionResult denied) return denied;
		return Ok(await approvalService.RecallAsync(employeeCode, weekStart, ct));
	}

	/// <summary>Approves as the CALLER — you can only approve using your own
	/// identity, never on someone else's behalf (Admin included). The comment
	/// body is optional (bulk approve sends none) - same optional-body
	/// convention as DELETE project-types/{id}.</summary>
	[HttpPost("{employeeCode}/{weekStart}/approve-level1")]
	public async Task<IActionResult> ApproveLevel1(string employeeCode, DateOnly weekStart, [FromBody] ApproveWeekRequest? request, CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		return Ok(await approvalService.ApproveLevel1Async(employeeCode, weekStart, CurrentUser.EmployeeCode, request?.Comment, ct));
	}

	[HttpPost("{employeeCode}/{weekStart}/approve-level2")]
	public async Task<IActionResult> ApproveLevel2(string employeeCode, DateOnly weekStart, [FromBody] ApproveWeekRequest? request, CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		return Ok(await approvalService.ApproveLevel2Async(employeeCode, weekStart, CurrentUser.EmployeeCode, request?.Comment, currentUser.IsAdmin, ct));
	}

	[HttpPost("{employeeCode}/{weekStart}/reject")]
	public async Task<IActionResult> Reject(string employeeCode, DateOnly weekStart, [FromBody] RejectWeekRequest request, CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		return Ok(await approvalService.RejectAsync(employeeCode, weekStart, CurrentUser.EmployeeCode, request.Reason, currentUser.IsAdmin, ct));
	}

	/// <summary>The calling approver's own pending queue (their Level 1 or Level 2 inbox).</summary>
	[HttpGet("pending")]
	public async Task<IActionResult> GetPending([FromQuery] bool level2, CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		return Ok(await approvalService.GetPendingForApproverAsync(CurrentUser.EmployeeCode, level2, currentUser.IsAdmin, ct));
	}

	/// <summary>The full-detail queue — flags, line-level detail, billable split —
	/// for the Approvals screen. Sorted flagged items first.</summary>
	[HttpGet("queue")]
	public async Task<IActionResult> GetQueue([FromQuery] bool level2, CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		return Ok(await approvalService.GetApprovalQueueAsync(CurrentUser.EmployeeCode, level2, currentUser.IsAdmin, ct));
	}

	/// <summary>Level 1 page, "Returned by Level 2" tab: weeks the caller
	/// approved at Level 1 that Level 2 sent back to the employee. View only.</summary>
	[HttpGet("returned")]
	public async Task<IActionResult> GetReturnedByLevel2(CancellationToken ct)
	{
		if (CurrentUser.EmployeeCode is null) return Unauthorized();
		return Ok(await approvalService.GetReturnedByLevel2Async(CurrentUser.EmployeeCode, ct));
	}

	/// <summary>Same scoping as Team Compliance: your own direct reports, or
	/// everyone if you're Admin.</summary>
	[HttpGet("{employeeCode}/{weekStart}/detail")]
	public async Task<IActionResult> GetWeekDetail(string employeeCode, DateOnly weekStart, CancellationToken ct)
	{
		if (currentUser.EmployeeCode is null) return Unauthorized();

		if (!currentUser.IsAdmin)
		{
			var directReports = await employeeService.GetDirectReportsAsync(currentUser.EmployeeCode, ct);
			if (!directReports.Any(e => e.EmployeeCode == employeeCode))
				return Forbid();
		}

		var result = await weekApprovalService.GetWeekDetailAsync(employeeCode, weekStart, ct);
		return result is null ? NotFound() : Ok(result);
	}
}