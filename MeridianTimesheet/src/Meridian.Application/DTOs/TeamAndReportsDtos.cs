namespace Meridian.Application.DTOs;

public record TeamComplianceRowDto(
	string EmployeeCode,
	string FullName,
	string Designation,
	string DepartmentName,
	string Status, // NotStarted, Draft, PendingL1, PendingL2, Approved, Rejected
	decimal TotalHours,
	bool HasLogged,
	decimal[] DailyHours,       // Mon..Sun
	string[] DailyDayTypes,     // Mon..Sun — W/WFH/L/H/O, drives the wireframe's per-day color coding
	string?[] DailyLeaveHalf,   // Mon..Sun — "LeaveFirstHalf"/"LeaveSecondHalf" where DailyDayTypes is "LH", else null
	decimal CapacityHours,
	decimal BillableHours,
	decimal PartialBillableHours,
	decimal NonBillableHours,
	// NEVER NOTIFY (Dec 2026): in Common/NotifyExclusions.cs - not offered in the Notify box.
	bool ExcludedFromNotify = false,
	// REPORTING MANAGER (Dec 2026): for the manager filter and "Reports to" line.
	string? ManagerName = null,
	// TEAM AND SKILLS (Dec 2026): shown under the name and matched by the search.
	string? Team = null,
	string? Skills = null
);

public record ProjectHoursReportRowDto(
	int ProjectId,
	string ProjectCode,
	string ProjectName,
	string AccountName,
	decimal BillableHours,
	decimal PartialBillableHours,
	decimal NonBillableHours,
	decimal TotalHours,
	int EmployeeCount
);

/// <summary>One row in any of the Reports screen's five rollup tabs — the
/// shape is identical whether rolling up by department, account, project,
/// resource, or task, only what Key/SubLabel mean changes per tab.</summary>
public record ReportRollupRowDto(
	string Key,
	string SubLabel,
	decimal TotalHours,
	decimal BillableHours,
	decimal PartialBillableHours,
	decimal NonBillableHours,
	int ResourceCount,
	// RESOURCE EXPANSION (Nov 2026): the employees behind this row, each with
	// their own hours split. Filled for the Department / Customer / Project
	// tabs only; null elsewhere.
	IReadOnlyList<ReportRollupRowDto>? Resources = null,
	// REPORT LEAVES (Dec 2026): set on the employee rows only, to match their leave days.
	string? EmployeeCode = null,
	// REPORT NOT STARTED (Dec 2026): on an employee row - nothing logged (Not Started), shown
	// with 0 h under their department and allocated projects / customers. On a group row -
	// how many of its people are Not Started.
	bool NotStarted = false,
	int NotStartedCount = 0,
	// RESOURCE-WISE TAB (Dec 2026): on a person's row - their available hours between the
	// report's dates (as on the Hours logged card); null when they don't fill a timesheet.
	decimal? AvailableHours = null,
	// REPORT LEAVES ON SCREEN (Dec 2026): leave days inside the report's dates (full day 1,
	// half day 0.5) - a person's own on their row, the sum of its people on a group row.
	// Same numbers as the Excel's Leaves column.
	decimal? LeaveDays = null,
	// REPORT CLIENT LOCATION (Dec 2026): on an employee row - the person is at a client
	// location (no timesheet; their working hours are shown as Billable).
	bool ClientLocation = false,
	// TEAM AND SKILLS (Dec 2026): on an employee row - shown under the name and matched by the search.
	string? Team = null,
	string? Skills = null
);

/// <summary>The full Reports screen payload — top KPIs plus all five rollup
/// views computed once from the same filtered dataset, so switching tabs on
/// the frontend doesn't need a fresh request.</summary>
/// <summary>REPORT TASK DETAILS (Dec 2026): one task line of one week, for the
/// "Task details" sheet of the report download. Hours are only the days inside
/// the report's dates (other days are 0), so Total matches the other sheets.</summary>
public record ReportTaskLineDto(
	DateOnly WeekStartDate,
	string EmployeeCode,
	string EmployeeName,
	string Designation,
	string Department,
	string CustomerName,
	// REPORT DEPARTMENT (Dec 2026): Department above is now the employee's own
	// department; this is the department of the customer the hours were logged on.
	string CustomerDepartment,
	string ProjectCode,
	string ProjectName,
	string UserStory,
	string Task,
	string Classification,
	decimal[] HoursByDay,
	decimal TotalHours,
	string WeekStatus);

public record ReportsSummaryDto(
	decimal ActualHours,
	decimal BillableHours,
	decimal TotalPartialBillableHours,
	decimal NonBillableHours,
	int ResourcesReporting,
	int ProjectsInScope,
	int TaskLineCount,
	IReadOnlyList<ReportRollupRowDto> DepartmentWise,
	IReadOnlyList<ReportRollupRowDto> AccountWise,
	IReadOnlyList<ReportRollupRowDto> ProjectWise,
	IReadOnlyList<ReportRollupRowDto> ResourceWise,
	IReadOnlyList<ReportRollupRowDto> TaskWise,
	// RESOURCES CARD (Dec 2026): everyone expected to log in this period (same people
	// and department filter as the report) - the card shows ResourcesReporting / TotalResources.
	int TotalResources = 0,
	// HOURS LOGGED CARD (Dec 2026): available hours between the report's dates for the people
	// who fill a timesheet - working days x 8 h, less holidays, W-OFFs and leave (half day 4 h),
	// the same as "x / 32 h" on My Timesheet. The card shows ActualHours / TotalAvailableHours.
	decimal TotalAvailableHours = 0,
	// RESOURCE-WISE TAB (Dec 2026): one row per person (with hours, or Not Started with 0 h),
	// A-Z, with AvailableHours and their project-wise logged hours in Resources. Separate from
	// ResourceWise, which the Excel's Resource-wise sheet keeps using unchanged.
	IReadOnlyList<ReportRollupRowDto>? ResourceProjectWise = null
);
