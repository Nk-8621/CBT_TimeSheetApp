using Meridian.Application.Interfaces.Services;
using Meridian.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController(IReportsService reportsService, IEmployeeService employeeService, IMasterDataService masterDataService, ICurrentUserService currentUser, IDayTypeResolutionService dayTypeResolutionService) : ControllerBase
{
	/// <summary>Hours by project for one week — Admin sees the whole
	/// organization, everyone else sees their own direct reports.</summary>
	[HttpGet("project-hours")]
	public async Task<IActionResult> GetProjectHours([FromQuery] DateOnly weekStart, CancellationToken ct)
	{
		if (currentUser.EmployeeCode is null) return Unauthorized();

		var scopeEmployees = currentUser.IsAdmin
			? await employeeService.GetAllAsync(ct)
			: await employeeService.GetDirectReportsAsync(currentUser.EmployeeCode, ct);

		// CLIENT LOCATION (Dec 2026): their hours are left out of all reports.
		var employeeIds = scopeEmployees.Where(e => !e.IsAtClientLocation).Select(e => e.Id).ToList();
		return Ok(await reportsService.GetProjectHoursAsync(employeeIds, weekStart, ct));
	}

	/// <summary>The full Reports screen: all 5 rollup dimensions (department,
	/// customer/internal, project, resource, module &amp; task), filterable by
	/// week range, department, and approval status. Admin sees the whole
	/// organization, everyone else sees their own direct reports.</summary>
	[HttpGet("summary")]
	public async Task<IActionResult> GetSummary(
		[FromQuery] DateOnly weekFrom, [FromQuery] DateOnly weekTo,
		[FromQuery] int? departmentId, [FromQuery] string approvalStatus, CancellationToken ct,
		// DATE RANGE (Nov 2026): optional exact From/To dates from the Reports page.
		// weekFrom/weekTo are still sent (the Mondays of those dates). To revert: remove these two.
		[FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null)
	{
		if (currentUser.EmployeeCode is null) return Unauthorized();

		var scopeEmployees = currentUser.IsAdmin
			? await employeeService.GetAllAsync(ct)
			: await employeeService.GetDirectReportsAsync(currentUser.EmployeeCode, ct);

		// CLIENT LOCATION (Dec 2026): they fill no timesheet, so they're kept out of the timesheet
		// part; REPORT CLIENT LOCATION (Dec 2026): passed apart, shown with their hours as Billable.
		var employeeIds = scopeEmployees.Where(e => !e.IsAtClientLocation).Select(e => e.Id).ToList();
		var clientLocationIds = scopeEmployees.Where(e => e.IsAtClientLocation).Select(e => e.Id).ToList();
		return Ok(await reportsService.GetSummaryAsync(employeeIds, weekFrom, weekTo, departmentId, approvalStatus, ct, from, to, clientLocationIds));
	}

	/// <summary>REPORTS DOWNLOAD (Nov 2026): the same report as /summary, as an
	/// Excel file (Summary + Department-wise + Customer-Internal + Project-wise
	/// sheets). Takes exactly the same filters and the same access rules.</summary>
	[HttpGet("summary/export")]
	public async Task<IActionResult> ExportSummary(
		[FromQuery] DateOnly weekFrom, [FromQuery] DateOnly weekTo,
		[FromQuery] int? departmentId, [FromQuery] string approvalStatus, CancellationToken ct,
		[FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null)
	{
		if (currentUser.EmployeeCode is null) return Unauthorized();

		var scopeEmployees = currentUser.IsAdmin
			? await employeeService.GetAllAsync(ct)
			: await employeeService.GetDirectReportsAsync(currentUser.EmployeeCode, ct);

		// CLIENT LOCATION (Dec 2026): same as /summary - client-location people passed apart.
		var employeeIds = scopeEmployees.Where(e => !e.IsAtClientLocation).Select(e => e.Id).ToList();
		var clientLocationIds = scopeEmployees.Where(e => e.IsAtClientLocation).Select(e => e.Id).ToList();
		var summary = await reportsService.GetSummaryAsync(employeeIds, weekFrom, weekTo, departmentId, approvalStatus, ct, from, to, clientLocationIds);

		// The details shown at the top of the Summary sheet.
		var fromDate = from ?? weekFrom;
		var toDate = to ?? weekTo.AddDays(6);
		var period = $"{fromDate:dd MMM yyyy} – {toDate:dd MMM yyyy}";

		var departmentName = "All departments";
		if (departmentId is int id)
		{
			var departments = await masterDataService.GetDepartmentsAsync(ct);
			departmentName = departments.FirstOrDefault(d => d.Id == id)?.Name ?? "All departments";
		}

		var statusLabel = approvalStatus switch
		{
			"sub" => "Submitted",
			"ok" => "Approved",
			_ => "All Timesheets",
		};

		var me = await employeeService.GetByCodeAsync(currentUser.EmployeeCode, ct);
		var generatedBy = me?.FullName ?? currentUser.EmployeeCode;

		// REPORT TASK DETAILS (Dec 2026): the task lines behind the same report.
		var taskLines = await reportsService.GetTaskDetailsAsync(employeeIds, weekFrom, weekTo, departmentId, approvalStatus, ct, from, to);
		// REPORT NOT STARTED (Dec 2026): people with nothing logged for a week are
		// added at the end of Task details (0 hours, "Not Started"), whatever the
		// status filter - so the file shows who is missing too.
		var notStarted = await reportsService.GetNotStartedLinesAsync(employeeIds, weekFrom, weekTo, departmentId, ct);
		taskLines = [.. taskLines, .. notStarted];

		// REPORT LEAVES (Dec 2026): day types (KEKA leave + approved requests, as on the
		// timesheet) for each person-week in Task details, so leave days show L / L½.
		// Every week of the report for everyone in Task details or under a Department /
		// Customer / Project row, so the Leaves column also counts weeks with no hours.
		var idByCode = scopeEmployees.ToDictionary(e => e.EmployeeCode.ToUpperInvariant(), e => e.Id);
		var reportCodes = taskLines.Select(l => l.EmployeeCode)
			.Concat(summary.DepartmentWise.Concat(summary.AccountWise).Concat(summary.ProjectWise)
				.SelectMany(r => r.Resources ?? []).Select(e => e.EmployeeCode ?? ""))
			.Where(c => c != "").Select(c => c.ToUpperInvariant()).Distinct().ToList();
		var weeks = new List<DateOnly>();
		for (var w = weekFrom; w <= weekTo; w = w.AddDays(7)) weeks.Add(w);
		var dayTypes = new Dictionary<(string EmployeeCode, DateOnly WeekStart), string[]>();
		var leaveDaysByCode = new Dictionary<string, decimal>();
		foreach (var code in reportCodes)
		{
			if (!idByCode.TryGetValue(code, out var employeeId)) continue;
			var leaveDays = 0m;
			foreach (var week in weeks)
			{
				var days = await dayTypeResolutionService.ResolveWeekAsync(employeeId, week, ct);
				dayTypes[(code, week)] = days.Select(d => d.DayType).ToArray();
				// REPORT LEAVES (Dec 2026): leave days inside the report's dates - full day 1, half day 0.5.
				leaveDays += days.Where(d => d.Date >= fromDate && d.Date <= toDate)
					.Sum(d => d.DayType == "L" ? 1m : d.DayType == "LH" ? 0.5m : 0m);
			}
			leaveDaysByCode[code] = leaveDays;
		}

		// REPORT MANAGER (Dec 2026): each person's reporting manager for Task details
		// (managers can be outside the caller's own scope, so look them up in everyone).
		var everyone = await employeeService.GetAllAsync(ct);
		var nameById = everyone.ToDictionary(e => e.Id, e => e.FullName);
		var managerByCode = scopeEmployees
			.Where(e => e.ManagerEmployeeId is int mid && nameById.ContainsKey(mid))
			.ToDictionary(e => e.EmployeeCode.ToUpperInvariant(), e => nameById[e.ManagerEmployeeId!.Value]);

		var bytes = ReportsExcelBuilder.Build(summary, period, departmentName, statusLabel, generatedBy, DateTime.Now, taskLines, dayTypes, fromDate, toDate, leaveDaysByCode, managerByCode);
		var fileName = $"Hours-Report-{fromDate:yyyy-MM-dd}-to-{toDate:yyyy-MM-dd}.xlsx";
		return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
	}
}
