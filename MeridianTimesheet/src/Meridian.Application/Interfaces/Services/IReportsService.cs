using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>Aggregate, project-level reporting — separate from ITeamService
/// (which is about per-person compliance) and ITimesheetService (which is
/// about one person's own entries).</summary>
public interface IReportsService
{
	/// <summary>Hours broken down by project, for one week, summed across the
	/// given set of employees. The caller (controller) decides which
	/// employees are in scope — direct reports for a manager, everyone for
	/// an Admin — this method just aggregates whatever list it's given.</summary>
	Task<IReadOnlyList<ProjectHoursReportRowDto>> GetProjectHoursAsync(
		IReadOnlyList<int> employeeIds, DateOnly weekStart, CancellationToken ct = default);

	/// <summary>The full Reports screen: all 5 rollup dimensions computed once
	/// over the same filtered dataset (week range, optional department,
	/// approval-status set), matching the original wireframe's filters.
	/// approvalStatus is one of "all" | "sub" | "ok" (all timesheets /
	/// submitted-or-beyond / fully approved only).</summary>
	Task<ReportsSummaryDto> GetSummaryAsync(
		IReadOnlyList<int> employeeIds,
		DateOnly weekFrom,
		DateOnly weekTo,
		int? departmentId,
		string approvalStatus,
		CancellationToken ct = default,
		// DATE RANGE (Nov 2026): optional exact dates. When given, only the days
		// between them are counted. To revert: remove these two parameters.
		DateOnly? fromDate = null,
		DateOnly? toDate = null,
		// REPORT CLIENT LOCATION (Dec 2026): people at a client location in the caller's scope -
		// shown with their working hours as Billable. Null/empty = none (as before).
		IReadOnlyList<int>? clientLocationIds = null,
		// REPORT CLIENT / PROJECT FILTER (Dec 2026): only that client's / project's hours and
		// people. Null = all (as before). The employee filter is applied to employeeIds.
		int? accountId = null,
		int? projectId = null);

	/// <summary>REPORT TASK DETAILS (Dec 2026): every task line behind the
	/// report, with exactly the same filters as GetSummaryAsync (employees,
	/// weeks, exact dates, department of the customer, approval status).</summary>
	Task<IReadOnlyList<ReportTaskLineDto>> GetTaskDetailsAsync(
		IReadOnlyList<int> employeeIds,
		DateOnly weekFrom,
		DateOnly weekTo,
		int? departmentId,
		string approvalStatus,
		CancellationToken ct = default,
		DateOnly? fromDate = null,
		DateOnly? toDate = null,
		// REPORT CLIENT / PROJECT FILTER (Dec 2026)
		int? accountId = null,
		int? projectId = null);

	/// <summary>REPORT NOT STARTED (Dec 2026): one line per person per week in the
	/// range with nothing logged and no timesheet (Not Started), for the Task details
	/// sheet of the download. Same people and department filter as the report; left
	/// out: client-location staff, people who don't fill a timesheet, people not yet
	/// in the app that week, and deactivated people.</summary>
	Task<IReadOnlyList<ReportTaskLineDto>> GetNotStartedLinesAsync(
		IReadOnlyList<int> employeeIds,
		DateOnly weekFrom,
		DateOnly weekTo,
		int? departmentId,
		CancellationToken ct = default,
		// REPORT CLIENT / PROJECT FILTER (Dec 2026): only people allocated to that client /
		// project that week.
		int? accountId = null,
		int? projectId = null);
}