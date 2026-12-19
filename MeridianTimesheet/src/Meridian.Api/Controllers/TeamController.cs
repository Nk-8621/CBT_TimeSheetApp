using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers
{
	[ApiController]
	[Route("api/team")]
	[Authorize]
	public class TeamController(ITeamService teamService, ICurrentUserService currentUser, IReportsService reportsService, IEmployeeService employeeService, IResourceUtilisationService resourceUtilisationService) : ControllerBase
	{
		/// <summary>The calling manager's own direct reports.</summary>
		[HttpGet("compliance")]
		public async Task<IActionResult> GetCompliance([FromQuery] DateOnly weekStart, CancellationToken ct)
		{
			if (currentUser.EmployeeCode is null) return Unauthorized();
			return Ok(await teamService.GetComplianceForManagerAsync(currentUser.EmployeeCode, weekStart, ct));
		}

		/// <summary>Everyone in the organization — Admin only.</summary>
		[HttpGet("compliance/all")]
		public async Task<IActionResult> GetComplianceAll([FromQuery] DateOnly weekStart, CancellationToken ct)
		{
			if (!currentUser.IsAdmin) return Forbid();
			return Ok(await teamService.GetComplianceForAllAsync(weekStart, ct));
		}

		/// <summary>TEAM COMPLIANCE DOWNLOAD (Dec 2026): the week as an Excel file -
		/// "Summary" (one row per person) and "Task details" (every task line, plus
		/// Not Started people). Same people as the screen: everyone for an admin,
		/// otherwise the caller's direct reports. manager (optional, the Reporting manager
		/// dropdown): only that manager's direct reports.</summary>
		[HttpGet("compliance/export")]
		public async Task<IActionResult> ExportCompliance([FromQuery] DateOnly weekStart, CancellationToken ct, [FromQuery] string? manager = null)
		{
			if (currentUser.EmployeeCode is null) return Unauthorized();

			IReadOnlyList<Meridian.Application.DTOs.TeamComplianceRowDto> people = currentUser.IsAdmin
				? await teamService.GetComplianceForAllAsync(weekStart, ct)
				: await teamService.GetComplianceForManagerAsync(currentUser.EmployeeCode, weekStart, ct);
			if (!string.IsNullOrWhiteSpace(manager))
				people = people.Where(p => string.Equals(p.ManagerName, manager.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

			var scope = currentUser.IsAdmin
				? await employeeService.GetAllAsync(ct)
				: await employeeService.GetDirectReportsAsync(currentUser.EmployeeCode, ct);
			var codes = people.Select(p => p.EmployeeCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
			var employeeIds = scope.Where(e => codes.Contains(e.EmployeeCode)).Select(e => e.Id).ToList();

			var taskLines = await reportsService.GetTaskDetailsAsync(employeeIds, weekStart, weekStart, null, "all", ct);
			var notStarted = await reportsService.GetNotStartedLinesAsync(employeeIds, weekStart, weekStart, null, ct);
			taskLines = [.. taskLines, .. notStarted];

			var me = await employeeService.GetByCodeAsync(currentUser.EmployeeCode, ct);
			var weekLabel = $"{weekStart:dd MMM} – {weekStart.AddDays(6):dd MMM yyyy}";
			var bytes = Meridian.Application.Services.ReportsExcelBuilder.BuildTeamCompliance(people, taskLines, weekLabel, me?.FullName ?? currentUser.EmployeeCode, DateTime.Now);
			return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Team-Compliance-{weekStart:dd-MMM-yyyy}.xlsx");
		}

		/// <summary>PEOPLE BY BILLING (Dec 2026): each person's allocation billing type for one
		/// month (B / PB / NB / MX / OH / NA - same rule as Resource Utilisation), for the
		/// caller's Team Compliance scope only: everyone for an admin, otherwise their
		/// own direct reports. month is 1-12.</summary>
		[HttpGet("billing-status")]
		public async Task<IActionResult> GetBillingStatus([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
		{
			if (currentUser.EmployeeCode is null) return Unauthorized();
			if (month < 1 || month > 12) return BadRequest();

			var report = await resourceUtilisationService.GetAsync(year, ct);
			HashSet<string>? scope = null;
			if (!currentUser.IsAdmin)
				scope = (await employeeService.GetDirectReportsAsync(currentUser.EmployeeCode, ct))
					.Select(e => e.EmployeeCode).ToHashSet(StringComparer.OrdinalIgnoreCase);

			var result = report.Rows
				.Where(r => scope is null || scope.Contains(r.EmployeeCode))
				.Select(r => new { r.EmployeeCode, Status = r.Months[month - 1]?.Status })
				.ToList();
			return Ok(result);
		}

		/// <summary>CLIENT LOCATION (Dec 2026): how many people at a client location are in
		/// the caller's Team Compliance scope (all of them for an admin).</summary>
		[HttpGet("client-location-count")]
		public async Task<IActionResult> GetClientLocationCount(CancellationToken ct)
		{
			if (currentUser.EmployeeCode is null) return Unauthorized();
			return Ok(await teamService.GetClientLocationCountAsync(currentUser.IsAdmin ? null : currentUser.EmployeeCode, ct));
		}
	}
}
