using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Enums;

namespace Meridian.Application.Services;

public class ReportsService(
	ITimeEntryRepository timeEntryRepository,
	IMasterDataRepository masterDataRepository,
	IWeekRecordRepository weekRecordRepository,
	IEmployeeRepository employeeRepository,
	IUserStoryRepository userStoryRepository,
	// HOURS LOGGED CARD (Dec 2026): each day's capacity, the same as on My Timesheet.
	IDayTypeResolutionService dayTypeResolutionService) : IReportsService
{
	// Matches the original wireframe's STATSETS exactly.
	private static readonly Dictionary<string, WeekStatus[]> StatusSets = new()
	{
		["all"] = [WeekStatus.Draft, WeekStatus.PendingL1, WeekStatus.PendingL2, WeekStatus.Approved, WeekStatus.Rejected],
		["sub"] = [WeekStatus.PendingL1, WeekStatus.PendingL2, WeekStatus.Approved],
		["ok"] = [WeekStatus.Approved],
	};

	/// <summary>DATE RANGE (Nov 2026): sum of a week line's hours on the days
	/// between fromDate and toDate (either may be null = open-ended).</summary>
	private static decimal HoursWithinDates(decimal[] hoursByDay, DateOnly weekStart, DateOnly? fromDate, DateOnly? toDate)
	{
		decimal total = 0;
		for (var i = 0; i < hoursByDay.Length; i++)
		{
			var day = weekStart.AddDays(i);
			if (fromDate is DateOnly from && day < from) continue;
			if (toDate is DateOnly to && day > to) continue;
			total += hoursByDay[i];
		}
		return total;
	}

	/// <summary>REPORT TASK DETAILS (Dec 2026): every task line behind the
	/// report, for the "Task details" sheet of the download. Uses exactly the
	/// same filters as GetSummaryAsync below (same loop, same skips), so the
	/// sheet's total matches the other sheets. GetSummaryAsync is unchanged.</summary>
	public async Task<IReadOnlyList<ReportTaskLineDto>> GetTaskDetailsAsync(
		IReadOnlyList<int> employeeIds, DateOnly weekFrom, DateOnly weekTo, int? departmentId, string approvalStatus,
		CancellationToken ct = default, DateOnly? fromDate = null, DateOnly? toDate = null,
		int? accountId = null, int? projectId = null)
	{
		var statusSet = StatusSets.TryGetValue(approvalStatus, out var s) ? s : StatusSets["all"];

		var deptById = (await masterDataRepository.GetDepartmentsAsync(ct)).ToDictionary(d => d.DepartmentId);
		var accountById = (await masterDataRepository.GetAccountsAsync(ct)).ToDictionary(a => a.AccountId);
		var projectById = (await masterDataRepository.GetProjectsAsync(ct)).ToDictionary(p => p.ProjectId);
		var moduleById = (await masterDataRepository.GetModulesAsync(ct: ct)).ToDictionary(m => m.ModuleId);
		var taskById = (await masterDataRepository.GetTasksAsync(ct: ct)).ToDictionary(t => t.TaskId);
		var employeeById = (await employeeRepository.GetAllAsync(ct)).ToDictionary(e => e.EmployeeId);

		var rangeEntries = await timeEntryRepository.GetForEmployeesAsync(employeeIds, weekFrom, weekTo, ct);
		var entriesByEmployeeWeek = rangeEntries.ToLookup(e => (e.EmployeeId, e.WeekStartDate));
		var rangeWeekRecords = await weekRecordRepository.GetForEmployeesAsync(employeeIds, weekFrom, weekTo, ct);
		var statusByEmployeeWeek = rangeWeekRecords.ToDictionary(w => (w.EmployeeId, w.WeekStartDate), w => w.Status);
		var storyNames = await userStoryRepository.GetNamesAsync(
			rangeEntries.Where(e => e.UserStoryId is not null).Select(e => e.UserStoryId!.Value).Distinct().ToList(), ct);

		var lines = new List<ReportTaskLineDto>();
		foreach (var employeeId in employeeIds)
		{
			for (var week = weekFrom; week <= weekTo; week = week.AddDays(7))
			{
				var status = statusByEmployeeWeek.TryGetValue((employeeId, week), out var recordedStatus) ? recordedStatus : WeekStatus.Draft;
				if (!statusSet.Contains(status)) continue;

				foreach (var entry in entriesByEmployeeWeek[(employeeId, week)])
				{
					// Only the days inside the report's dates (same as the summary).
					var hoursByDay = entry.HoursByDay.ToArray();
					if (fromDate is not null || toDate is not null)
						for (var i = 0; i < hoursByDay.Length; i++)
						{
							var day = week.AddDays(i);
							if ((fromDate is DateOnly from && day < from) || (toDate is DateOnly to && day > to)) hoursByDay[i] = 0;
						}
					var hours = hoursByDay.Sum();
					if (hours == 0) continue;
					if (!projectById.TryGetValue(entry.ProjectId, out var project)) continue;
					if (!accountById.TryGetValue(project.AccountId, out var account)) continue;
					// REPORT CLIENT / PROJECT FILTER (Dec 2026)
					if (accountId is int lineAccount && account.AccountId != lineAccount) continue;
					if (projectId is int lineProject && entry.ProjectId != lineProject) continue;
					// REPORT DEPARTMENT (Dec 2026): department = the employee's own (main)
					// department, not the customer's. To revert: use account.DepartmentId here.
					var employeeDeptId = employeeById.TryGetValue(employeeId, out var emp) ? emp.DepartmentId : 0;
					if (departmentId is int filterDept && employeeDeptId != filterDept) continue;

					employeeById.TryGetValue(employeeId, out var employee);
					var storyName = entry.UserStoryId is int sid && storyNames.TryGetValue(sid, out var n) ? n : "";
					// Story lines keep the task name in Note; older lines use Module > Task (+ note).
					string taskText;
					if (entry.UserStoryId is not null) taskText = entry.Note ?? "";
					else
					{
						var taskName = taskById.TryGetValue(entry.TaskId, out var t) ? t.Name : "";
						var moduleName = moduleById.TryGetValue(entry.ModuleId, out var m) ? m.Name : "";
						taskText = string.Join(" › ", new[] { moduleName, taskName }.Where(x => !string.IsNullOrWhiteSpace(x)));
						if (!string.IsNullOrWhiteSpace(entry.Note)) taskText = taskText.Length > 0 ? $"{taskText} - {entry.Note}" : entry.Note;
					}

					lines.Add(new ReportTaskLineDto(
						week,
						employee?.EmployeeCode ?? "",
						employee?.FullName ?? "",
						employee?.Designation ?? "",
						deptById.TryGetValue(employeeDeptId, out var d) ? d.Name : "",
						account.Name,
						deptById.TryGetValue(account.DepartmentId, out var cd) ? cd.Name : "",
						project.Code,
						project.Name,
						storyName,
						taskText,
						entry.Classification switch { "Billable" => "Billable", "PartialBillable" => "Partial billable", _ => "Non-billable" },
						hoursByDay,
						hours,
						status switch
						{
							WeekStatus.PendingL1 => "Pending Level 1",
							WeekStatus.PendingL2 => "Pending Level 2",
							WeekStatus.Approved => "Approved",
							WeekStatus.Rejected => "Returned",
							_ => "Draft",
						}));
				}
			}
		}

		return lines
			.OrderBy(l => l.EmployeeName).ThenBy(l => l.WeekStartDate)
			.ThenBy(l => l.CustomerName).ThenBy(l => l.ProjectName).ThenBy(l => l.UserStory).ThenBy(l => l.Task)
			.ToList();
	}

	public async Task<IReadOnlyList<ReportTaskLineDto>> GetNotStartedLinesAsync(
		IReadOnlyList<int> employeeIds, DateOnly weekFrom, DateOnly weekTo, int? departmentId, CancellationToken ct = default,
		int? accountId = null, int? projectId = null)
	{
		var deptById = (await masterDataRepository.GetDepartmentsAsync(ct)).ToDictionary(d => d.DepartmentId);
		// REPORT NOT STARTED (Dec 2026): the same rule as the Department / Customer / Project views.
		var notStarted = await FindNotStartedAsync(employeeIds, weekFrom, weekTo, departmentId, ct);
		// REPORT CLIENT / PROJECT FILTER (Dec 2026): only people allocated to that client / project,
		// with the project running that week - the same rule as the screen's Customer / Project tabs.
		if (accountId is not null || projectId is not null)
		{
			var filterProjects = (await masterDataRepository.GetProjectsWithAllocationsAsync(ct))
				.Where(p => (accountId is not int fa || p.AccountId == fa) && (projectId is not int fp || p.ProjectId == fp))
				.SelectMany(p => p.EmployeeAllocations.Select(a => (a.EmployeeId, Project: p)))
				.ToLookup(x => x.EmployeeId, x => x.Project);
			notStarted = notStarted.Where(n => filterProjects[n.Employee.EmployeeId].Any(p =>
				(p.StartDate is not DateOnly ps || ps <= n.Week.AddDays(6)) && (p.EndDate is not DateOnly pe || pe >= n.Week))).ToList();
		}

		var lines = new List<ReportTaskLineDto>();
		foreach (var (e, week) in notStarted)
		{
			var deptName = deptById.TryGetValue(e.DepartmentId, out var dept) ? dept.Name : "—";
			lines.Add(new ReportTaskLineDto(week, e.EmployeeCode, e.FullName, e.Designation, deptName,
				"—", "—", "—", "—", "—", "—", "—", new decimal[7], 0m, "Not Started"));
		}
		return lines.OrderBy(l => l.WeekStartDate).ThenBy(l => l.EmployeeName).ToList();
	}

	/// <summary>REPORT NOT STARTED (Dec 2026): each person-week of the report with nothing
	/// logged - no hours that week and the week not submitted (Draft, or no record yet). Only
	/// people who fill a timesheet (same rule as the My Timesheet menu), are active, aren't
	/// at a client location, were already in the app that week, and match the department
	/// filter. Used by Task details and by the Department / Customer / Project views.</summary>
	private async Task<List<(Meridian.Domain.Entities.Employee Employee, DateOnly Week)>> FindNotStartedAsync(
		IReadOnlyList<int> employeeIds, DateOnly weekFrom, DateOnly weekTo, int? departmentId, CancellationToken ct)
	{
		var employeeById = (await employeeRepository.GetAllAsync(ct)).ToDictionary(e => e.EmployeeId);
		var withHours = (await timeEntryRepository.GetForEmployeesAsync(employeeIds, weekFrom, weekTo, ct))
			.Where(e => e.TotalHours > 0)
			.Select(e => (e.EmployeeId, e.WeekStartDate))
			.ToHashSet();
		// A week that was submitted or returned (even with 0 h) isn't "Not Started".
		var submitted = (await weekRecordRepository.GetForEmployeesAsync(employeeIds, weekFrom, weekTo, ct))
			.Where(w => w.Status != WeekStatus.Draft)
			.Select(w => (w.EmployeeId, w.WeekStartDate))
			.ToHashSet();

		var result = new List<(Meridian.Domain.Entities.Employee Employee, DateOnly Week)>();
		foreach (var id in employeeIds.Distinct())
		{
			if (!employeeById.TryGetValue(id, out var e) || !e.IsActive || e.IsAtClientLocation) continue;
			if (departmentId is int d && e.DepartmentId != d) continue;
			if (!AccessControlService.RequiresTimesheet(e)) continue; // same rule as the My Timesheet menu

			for (var week = weekFrom; week <= weekTo; week = week.AddDays(7))
			{
				if (DateOnly.FromDateTime(e.CreatedAt) > week.AddDays(6)) continue; // not in the app yet that week
				if (withHours.Contains((id, week)) || submitted.Contains((id, week))) continue;
				result.Add((e, week));
			}
		}
		return result;
	}

	private record Contribution(int DeptId, int AccountId, int ProjectId, int ModuleId, int TaskId, int EmployeeId, string Classification, decimal Hours);

	public async Task<IReadOnlyList<ProjectHoursReportRowDto>> GetProjectHoursAsync(
		IReadOnlyList<int> employeeIds, DateOnly weekStart, CancellationToken ct = default)
	{
		var projects = await masterDataRepository.GetProjectsAsync(ct);
		var accounts = await masterDataRepository.GetAccountsAsync(ct);
		var accountById = accounts.ToDictionary(a => a.AccountId);

		var billable = new Dictionary<int, decimal>();
		var partialBillable = new Dictionary<int, decimal>();
		var nonBillable = new Dictionary<int, decimal>();
		var employeesByProject = new Dictionary<int, HashSet<int>>();

		// One query for everyone's lines this week, instead of one per employee.
		var weekEntries = await timeEntryRepository.GetForEmployeesAsync(employeeIds, weekStart, weekStart, ct);
		foreach (var employeeEntries in weekEntries.GroupBy(e => e.EmployeeId))
		{
			var employeeId = employeeEntries.Key;
			foreach (var entry in employeeEntries)
			{
				var hours = entry.TotalHours;
				if (hours == 0) continue;

				if (entry.Classification == "Billable") billable[entry.ProjectId] = billable.GetValueOrDefault(entry.ProjectId) + hours;
				else if (entry.Classification == "PartialBillable") partialBillable[entry.ProjectId] = partialBillable.GetValueOrDefault(entry.ProjectId) + hours;
				else nonBillable[entry.ProjectId] = nonBillable.GetValueOrDefault(entry.ProjectId) + hours;

				if (!employeesByProject.TryGetValue(entry.ProjectId, out var set))
					employeesByProject[entry.ProjectId] = set = [];
				set.Add(employeeId);
			}
		}

		var touchedProjectIds = billable.Keys.Union(partialBillable.Keys).Union(nonBillable.Keys).ToHashSet();

		return projects
			.Where(p => touchedProjectIds.Contains(p.ProjectId))
			.Select(p =>
			{
				var b = billable.GetValueOrDefault(p.ProjectId);
				var pb = partialBillable.GetValueOrDefault(p.ProjectId);
				var nb = nonBillable.GetValueOrDefault(p.ProjectId);
				var accountName = accountById.TryGetValue(p.AccountId, out var acc) ? acc.Name : "—";
				return new ProjectHoursReportRowDto(
					p.ProjectId, p.Code, p.Name, accountName, b, pb, nb, b + pb + nb,
					employeesByProject.GetValueOrDefault(p.ProjectId)?.Count ?? 0
				);
			})
			.OrderByDescending(r => r.TotalHours)
			.ToList();
	}

	public async Task<ReportsSummaryDto> GetSummaryAsync(
		IReadOnlyList<int> employeeIds, DateOnly weekFrom, DateOnly weekTo, int? departmentId, string approvalStatus, CancellationToken ct = default,
		DateOnly? fromDate = null, DateOnly? toDate = null, IReadOnlyList<int>? clientLocationIds = null,
		int? accountId = null, int? projectId = null)
	{
		var statusSet = StatusSets.TryGetValue(approvalStatus, out var s) ? s : StatusSets["all"];

		var deptById = (await masterDataRepository.GetDepartmentsAsync(ct)).ToDictionary(d => d.DepartmentId);
		var accountById = (await masterDataRepository.GetAccountsAsync(ct)).ToDictionary(a => a.AccountId);
		var projectById = (await masterDataRepository.GetProjectsAsync(ct)).ToDictionary(p => p.ProjectId);
		var moduleById = (await masterDataRepository.GetModulesAsync(ct: ct)).ToDictionary(m => m.ModuleId);
		var taskById = (await masterDataRepository.GetTasksAsync(ct: ct)).ToDictionary(t => t.TaskId);
		var employeeById = (await employeeRepository.GetAllAsync(ct)).ToDictionary(e => e.EmployeeId);

		var weeksInRange = new List<DateOnly>();
		for (var w = weekFrom; w <= weekTo; w = w.AddDays(7))
			weeksInRange.Add(w);

		// Everything for the whole range in two queries (lines + week statuses),
		// instead of two queries per employee per week.
		var rangeEntries = await timeEntryRepository.GetForEmployeesAsync(employeeIds, weekFrom, weekTo, ct);
		var entriesByEmployeeWeek = rangeEntries.ToLookup(e => (e.EmployeeId, e.WeekStartDate));
		var rangeWeekRecords = await weekRecordRepository.GetForEmployeesAsync(employeeIds, weekFrom, weekTo, ct);
		var statusByEmployeeWeek = rangeWeekRecords.ToDictionary(w => (w.EmployeeId, w.WeekStartDate), w => w.Status);

		var contributions = new List<Contribution>();
		foreach (var employeeId in employeeIds)
		{
			foreach (var week in weeksInRange)
			{
				// No week record yet means the week was never submitted - a Draft.
				var status = statusByEmployeeWeek.TryGetValue((employeeId, week), out var recordedStatus) ? recordedStatus : WeekStatus.Draft;
				if (!statusSet.Contains(status)) continue;

				var entries = entriesByEmployeeWeek[(employeeId, week)];
				foreach (var entry in entries)
				{
					// DATE RANGE (Nov 2026): with exact dates, count only the days of this
					// week that fall between them (e.g. from a Wednesday = Wed..Sun).
					// To revert: go back to just "var hours = entry.TotalHours;".
					var hours = fromDate is null && toDate is null
						? entry.TotalHours
						: HoursWithinDates(entry.HoursByDay, week, fromDate, toDate);
					if (hours == 0) continue;
					if (!projectById.TryGetValue(entry.ProjectId, out var project)) continue;
					if (!accountById.TryGetValue(project.AccountId, out var account)) continue;

					// REPORT DEPARTMENT (Dec 2026): department = the employee's own (main)
					// department, not the customer's. To revert: use account.DepartmentId here.
					var employeeDeptId = employeeById.TryGetValue(employeeId, out var emp) ? emp.DepartmentId : 0;
					if (departmentId is int filterDept && employeeDeptId != filterDept) continue;

					contributions.Add(new Contribution(
						employeeDeptId, account.AccountId, entry.ProjectId, entry.ModuleId, entry.TaskId,
						employeeId, entry.Classification, hours));
				}
			}
		}

		// REPORT CLIENT / PROJECT FILTER (Dec 2026): with a client or project picked, only its hours
		// and its people count everywhere below (cards, tabs, Total hours). Not Started and
		// client-location people are kept only under that client / project.
		var filtered = accountId is not null || projectId is not null;
		bool MatchesFilter(Contribution c) => (accountId is not int fa || c.AccountId == fa) && (projectId is not int fp || c.ProjectId == fp);
		if (filtered) contributions = contributions.Where(MatchesFilter).ToList();

		// REPORT NOT STARTED (Dec 2026): people with nothing logged for a week are shown with
		// 0 h under their department and under every project they're allocated to that runs
		// that week (and its customer) - not when the report is filtered to Approved only.
		// Kept apart from `contributions`, so hours, KPI cards, Resource-wise and Task-wise
		// are unchanged.
		var notStartedContributions = new List<Contribution>();
		var notStartedIds = new HashSet<int>();
		if (approvalStatus != "ok")
		{
			var projectsByEmployee = (await masterDataRepository.GetProjectsWithAllocationsAsync(ct))
				.SelectMany(p => p.EmployeeAllocations.Select(a => (a.EmployeeId, Project: p)))
				.ToLookup(x => x.EmployeeId, x => x.Project);
			foreach (var (notStartedEmployee, week) in await FindNotStartedAsync(employeeIds, weekFrom, weekTo, departmentId, ct))
			{
				notStartedIds.Add(notStartedEmployee.EmployeeId);
				var weekEnd = week.AddDays(6);
				var running = projectsByEmployee[notStartedEmployee.EmployeeId]
					.Where(p => (p.StartDate is not DateOnly ps || ps <= weekEnd) && (p.EndDate is not DateOnly pe || pe >= week))
					.ToList();
				// No running allocation: shown under the department only (AccountId / ProjectId 0).
				if (running.Count == 0)
					notStartedContributions.Add(new Contribution(notStartedEmployee.DepartmentId, 0, 0, 0, 0, notStartedEmployee.EmployeeId, "", 0m));
				foreach (var p in running)
					notStartedContributions.Add(new Contribution(notStartedEmployee.DepartmentId, p.AccountId, p.ProjectId, 0, 0, notStartedEmployee.EmployeeId, "", 0m));
			}
		}

		if (filtered)
		{
			notStartedContributions = notStartedContributions.Where(MatchesFilter).ToList();
			notStartedIds = notStartedContributions.Select(c => c.EmployeeId).ToHashSet();
		}

		// REPORT CLIENT LOCATION (Dec 2026): people at a client location fill no timesheet and are
		// Billable. Each is shown with all the working hours between the report's dates (holidays and
		// week-offs 0, leave counted as a full day - the same as their Total hours) as Billable hours:
		// the full hours under their department, and split equally between the projects they're
		// allocated to that run each week (and those projects' customers). Their hours go into the
		// cards and the Resource-wise tab too, but not into Task-wise. Shown with every status filter.
		var clientContributions = new List<Contribution>();
		var clientIds = new HashSet<int>();
		var clientHoursById = new Dictionary<int, decimal>();
		var clientLeaveById = new Dictionary<int, decimal>();
		if (clientLocationIds is { Count: > 0 })
		{
			var clientRangeStart = fromDate ?? weekFrom;
			var clientRangeEnd = toDate ?? weekTo.AddDays(6);
			var clientProjects = (await masterDataRepository.GetProjectsWithAllocationsAsync(ct))
				.SelectMany(p => p.EmployeeAllocations.Select(a => (a.EmployeeId, Project: p)))
				.ToLookup(x => x.EmployeeId, x => x.Project);
			foreach (var clientId in clientLocationIds.Distinct())
			{
				if (!employeeById.TryGetValue(clientId, out var clientPerson) || !clientPerson.IsActive || !clientPerson.IsAtClientLocation) continue;
				if (departmentId is int clientDept && clientPerson.DepartmentId != clientDept) continue;
				foreach (var clientWeek in weeksInRange)
				{
					var clientDays = (await dayTypeResolutionService.ResolveWeekAsync(clientId, clientWeek, ct))
						.Where(d => d.Date >= clientRangeStart && d.Date <= clientRangeEnd)
						.ToList();
					clientLeaveById[clientId] = clientLeaveById.GetValueOrDefault(clientId)
						+ clientDays.Sum(d => d.DayType == "L" ? 1m : d.DayType == "LH" ? 0.5m : 0m);
					var clientWeekHours = clientDays
						.Sum(d => d.DayType is "L" or "LH" ? Meridian.Application.Common.WeekMath.StandardHoursPerDay : d.CapacityHours);
					if (clientWeekHours == 0) continue;
					clientIds.Add(clientId);
					clientHoursById[clientId] = clientHoursById.GetValueOrDefault(clientId) + clientWeekHours;
					var clientWeekEnd = clientWeek.AddDays(6);
					var clientRunning = clientProjects[clientId]
						.Where(p => (p.StartDate is not DateOnly ps || ps <= clientWeekEnd) && (p.EndDate is not DateOnly pe || pe >= clientWeek))
						.OrderBy(p => p.ProjectId)
						.ToList();
					// No running allocation: under the department only (AccountId / ProjectId 0).
					if (clientRunning.Count == 0)
					{
						clientContributions.Add(new Contribution(clientPerson.DepartmentId, 0, 0, 0, 0, clientId, "Billable", clientWeekHours));
						continue;
					}
					// Equal shares (2 decimals); the last project takes what's left, so they add up exactly.
					var clientShare = Math.Round(clientWeekHours / clientRunning.Count, 2);
					for (var clientIndex = 0; clientIndex < clientRunning.Count; clientIndex++)
					{
						var clientProject = clientRunning[clientIndex];
						var clientHoursHere = clientIndex == clientRunning.Count - 1 ? clientWeekHours - clientShare * (clientRunning.Count - 1) : clientShare;
						clientContributions.Add(new Contribution(clientPerson.DepartmentId, clientProject.AccountId, clientProject.ProjectId, 0, 0, clientId, "Billable", clientHoursHere));
					}
				}
			}
		}

		// REPORT CLIENT / PROJECT FILTER (Dec 2026): a client-location person counts only with their
		// share under that client / project - that share is also their Total hours.
		if (filtered)
		{
			clientContributions = clientContributions.Where(MatchesFilter).ToList();
			clientIds = clientContributions.Select(c => c.EmployeeId).ToHashSet();
			clientHoursById = clientContributions.GroupBy(c => c.EmployeeId).ToDictionary(g => g.Key, g => g.Sum(c => c.Hours));
		}

		// How an employee is labelled - used by the Resource-wise list and by
		// the employee rows shown when a Department / Customer / Project row is expanded.
		(string Label, string Sub) ResourceLabel(int id)
		{
			if (!employeeById.TryGetValue(id, out var e)) return ("—", "—");
			var deptName = deptById.TryGetValue(e.DepartmentId, out var d) ? d.Name : "—";
			return (e.FullName, $"{e.Designation} · {deptName}");
		}

		List<ReportRollupRowDto> BuildRollup(IEnumerable<IGrouping<int, Contribution>> groups, Func<int, (string Label, string Sub)> labelOf, bool includeResources = false, bool employeeLevel = false)
		{
			return groups
				.Select(g =>
				{
					var (label, sub) = labelOf(g.Key);
					var billable = g.Where(x => x.Classification == "Billable").Sum(x => x.Hours);
					var partialBillable = g.Where(x => x.Classification == "PartialBillable").Sum(x => x.Hours);
					var nonBillable = g.Where(x => x.Classification == "NonBillable").Sum(x => x.Hours);
					var total = g.Sum(x => x.Hours);
					var resources = g.Select(x => x.EmployeeId).Distinct().Count();
					var resourceRows = includeResources
						? BuildRollup(g.GroupBy(x => x.EmployeeId), ResourceLabel, employeeLevel: true)
						: null;
					var employeeCode = employeeLevel && employeeById.TryGetValue(g.Key, out var who) ? who.EmployeeCode : null;
					// REPORT NOT STARTED (Dec 2026): 0 h here and Not Started in a week of the report.
					var notStarted = employeeLevel && total == 0 && notStartedIds.Contains(g.Key);
					var notStartedCount = resourceRows?.Count(r => r.NotStarted) ?? 0;
					// REPORT CLIENT LOCATION (Dec 2026)
					var clientLocation = employeeLevel && clientIds.Contains(g.Key);
					// TEAM AND SKILLS (Dec 2026): on employee rows, for the line under the name and the search.
					var rowPerson = employeeLevel && employeeById.TryGetValue(g.Key, out var tp) ? tp : null;
					return new ReportRollupRowDto(label, sub, total, billable, partialBillable, nonBillable, resources, resourceRows, employeeCode,
						notStarted, notStartedCount, ClientLocation: clientLocation, Team: rowPerson?.Team, Skills: rowPerson?.Skills);
				})
				.OrderByDescending(r => r.TotalHours)
				.ToList();
		}

		var deptWise = BuildRollup(contributions.Concat(notStartedContributions).Concat(clientContributions).GroupBy(c => c.DeptId), id =>
			deptById.TryGetValue(id, out var d) ? (d.Name, d.Code) : ("—", "—"), includeResources: true);

		var accWise = BuildRollup(contributions.Concat(notStartedContributions.Where(c => c.AccountId != 0))
			.Concat(clientContributions.Where(c => c.AccountId != 0)).GroupBy(c => c.AccountId), id =>
		{
			if (!accountById.TryGetValue(id, out var a)) return ("—", "—");
			var deptName = deptById.TryGetValue(a.DepartmentId, out var d) ? d.Name : "—";
			return (a.Name, $"{a.AccountType} · {deptName}");
		}, includeResources: true);

		// How a project is labelled - Project-wise tab, and the project lines of the Resource-wise tab.
		(string Label, string Sub) ProjectLabel(int id)
		{
			if (!projectById.TryGetValue(id, out var p)) return ("—", "—");
			var accName = accountById.TryGetValue(p.AccountId, out var a) ? a.Name : "—";
			return (p.Name, $"{p.Code} · {accName}");
		}

		var projWise = BuildRollup(contributions.Concat(notStartedContributions.Where(c => c.ProjectId != 0))
			.Concat(clientContributions.Where(c => c.ProjectId != 0)).GroupBy(c => c.ProjectId), ProjectLabel, includeResources: true);

		var resWise = BuildRollup(contributions.Concat(clientContributions).GroupBy(c => c.EmployeeId), ResourceLabel);

		var taskWise = BuildRollup(contributions.GroupBy(c => c.TaskId), id =>
		{
			if (!taskById.TryGetValue(id, out var t)) return ($"Task #{id}", "—");
			var moduleName = moduleById.TryGetValue(t.ModuleId, out var m) ? m.Name : "—";
			var projName = m is not null && projectById.TryGetValue(m.ProjectId, out var p) ? p.Name : "—";
			return (t.Name, $"{moduleName} · {projName}");
		});

		// REPORT CLIENT LOCATION (Dec 2026): their hours count in Hours logged and Billable.
		var totalHours = contributions.Sum(c => c.Hours) + clientContributions.Sum(c => c.Hours);
		var totalBillable = contributions.Where(c => c.Classification == "Billable").Sum(c => c.Hours) + clientContributions.Sum(c => c.Hours);
		var totalPartialBillable = contributions.Where(c => c.Classification == "PartialBillable").Sum(c => c.Hours);
		var totalNonBillable = contributions.Where(c => c.Classification == "NonBillable").Sum(c => c.Hours);

		// RESOURCES CARD (Dec 2026): the same people Team Compliance counts as "in scope" -
		// every active employee in the report's scope and department filter (client-location
		// staff are already left out of employeeIds) - plus anyone who logged anyway, so the
		// count never exceeds the total.
		var reportingIds = contributions.Select(c => c.EmployeeId).ToHashSet();
		reportingIds.UnionWith(clientIds); // REPORT CLIENT LOCATION (Dec 2026)
		var expectedIds = new HashSet<int>(reportingIds);
		// REPORT CLIENT / PROJECT FILTER (Dec 2026): with a filter, only the people under it.
		if (filtered) expectedIds.UnionWith(notStartedIds);
		// A deactivated person is counted only for weeks they have data in - the same
		// rule Team Compliance uses (any task line or timesheet record that week).
		var hadDataIds = rangeEntries.Select(x => x.EmployeeId)
			.Concat(rangeWeekRecords.Select(x => x.EmployeeId))
			.ToHashSet();
		foreach (var id in filtered ? Array.Empty<int>() : employeeIds)
		{
			if (!employeeById.TryGetValue(id, out var e)) continue;
			if (!e.IsActive && !hadDataIds.Contains(id)) continue;
			if (departmentId is int filterDept && e.DepartmentId != filterDept) continue;
			expectedIds.Add(id);
		}

		// HOURS LOGGED CARD (Dec 2026): available hours between the report's dates for everyone
		// in scope who fills a timesheet (same rule as the My Timesheet menu): each day's
		// capacity as on My Timesheet - holidays, W-OFFs and leave count 0, half-day leave 4 h.
		// Days before the person was added to the app don't count.
		var rangeStart = fromDate ?? weekFrom;
		var rangeEnd = toDate ?? weekTo.AddDays(6);
		var totalAvailableHours = 0m;
		// RESOURCE-WISE TAB (Dec 2026): the same available hours, per person.
		var availableByEmployee = new Dictionary<int, decimal>();
		// REPORT LEAVES ON SCREEN (Dec 2026): leave days of everyone shown in the tabs, read from
		// the same calendar in the same pass (full day 1, half day 0.5) - as the Excel does.
		var leaveByEmployee = new Dictionary<int, decimal>();
		var reportPeople = contributions.Select(c => c.EmployeeId).Concat(notStartedContributions.Select(c => c.EmployeeId)).ToHashSet();
		foreach (var availableId in employeeIds.Distinct())
		{
			if (!employeeById.TryGetValue(availableId, out var person)) continue;
			var countsAvailable = person.IsActive && !person.IsAtClientLocation
				&& (departmentId is not int availableDept || person.DepartmentId == availableDept)
				&& AccessControlService.RequiresTimesheet(person);
			var inReport = reportPeople.Contains(availableId);
			if (filtered) countsAvailable = countsAvailable && inReport; // REPORT CLIENT / PROJECT FILTER (Dec 2026)
			// TOTAL HOURS IN THE TABS (Dec 2026): every active person in the department filter (they make
			// up their department's Total), plus everyone shown in the report.
			var countsPeriod = inReport || (!filtered && person.IsActive && (departmentId is not int periodDept || person.DepartmentId == periodDept));
			if (!countsAvailable && !countsPeriod) continue;
			var addedOn = DateOnly.FromDateTime(person.CreatedAt);
			foreach (var availableWeek in weeksInRange)
			{
				var addedBeforeWeekEnd = addedOn <= availableWeek.AddDays(6);
				var days = await dayTypeResolutionService.ResolveWeekAsync(availableId, availableWeek, ct);
				if (countsAvailable && addedBeforeWeekEnd)
				{
					var weekAvailable = days
						.Where(d => d.Date >= rangeStart && d.Date <= rangeEnd && d.Date >= addedOn)
						.Sum(d => d.CapacityHours);
					totalAvailableHours += weekAvailable;
				}
				// TOTAL HOURS IN THE TABS (Dec 2026): the period's working hours - every working day x 8 h,
				// holidays and week-offs 0 (the person's own calendar). Leave is NOT taken off (a leave or
				// half-day leave counts as a full day), and the whole period counts even for someone added
				// to the app part-way through. The Hours logged card is unchanged.
				if (countsPeriod)
				{
					var weekTotal = days
						.Where(d => d.Date >= rangeStart && d.Date <= rangeEnd)
						.Sum(d => d.DayType is "L" or "LH" ? Meridian.Application.Common.WeekMath.StandardHoursPerDay : d.CapacityHours);
					availableByEmployee[availableId] = availableByEmployee.GetValueOrDefault(availableId) + weekTotal;
				}
				if (inReport)
					leaveByEmployee[availableId] = leaveByEmployee.GetValueOrDefault(availableId) + days
						.Where(d => d.Date >= rangeStart && d.Date <= rangeEnd)
						.Sum(d => d.DayType == "L" ? 1m : d.DayType == "LH" ? 0.5m : 0m);
			}
		}

		// REPORT CLIENT LOCATION (Dec 2026): their hours are also their Total hours (and add to the
		// Hours logged card's total), with their leave days for the Leaves column.
		foreach (var clientId in clientIds)
		{
			var clientTotal = clientHoursById.GetValueOrDefault(clientId);
			totalAvailableHours += clientTotal;
			availableByEmployee[clientId] = clientTotal;
			leaveByEmployee[clientId] = clientLeaveById.GetValueOrDefault(clientId);
		}

		// DEPARTMENT TOTAL HOURS (Dec 2026): a department's Total hours = the period's working hours of
		// ALL its active employees (and anyone of it shown in the report), whether they logged or not.
		var departmentTotalByName = availableByEmployee
			.Where(x => employeeById.ContainsKey(x.Key))
			.GroupBy(x => deptById.TryGetValue(employeeById[x.Key].DepartmentId, out var totalDept) ? totalDept.Name : "—")
			.ToDictionary(g => g.Key, g => g.Sum(x => x.Value));

		// RESOURCE-WISE TAB (Dec 2026): one row per person - everyone with hours, plus Not Started
		// people with 0 h (not with the Approved filter) - A-Z, with their available hours and
		// their project-wise logged hours underneath. ResourceWise (the Excel sheet) is unchanged.
		var employeeIdByCode = employeeById.Values
			.GroupBy(e => e.EmployeeCode, StringComparer.OrdinalIgnoreCase)
			.ToDictionary(g => g.Key, g => g.First().EmployeeId, StringComparer.OrdinalIgnoreCase);
		var contributionsByEmployee = contributions.Concat(clientContributions.Where(c => c.ProjectId != 0)).ToLookup(c => c.EmployeeId);
		var resourceProjectWise = BuildRollup(contributions.Concat(notStartedContributions).Concat(clientContributions).GroupBy(c => c.EmployeeId), ResourceLabel, employeeLevel: true)
			.Select(row =>
			{
				var personId = row.EmployeeCode is string code && employeeIdByCode.TryGetValue(code, out var foundId) ? foundId : 0;
				return row with
				{
					Resources = BuildRollup(contributionsByEmployee[personId].GroupBy(c => c.ProjectId), ProjectLabel),
					AvailableHours = availableByEmployee.TryGetValue(personId, out var available) ? available : null,
					LeaveDays = leaveByEmployee.GetValueOrDefault(personId),
				};
			})
			.OrderBy(r => r.Key, StringComparer.OrdinalIgnoreCase)
			.ToList();

		// REPORT LEAVES ON SCREEN (Dec 2026): Department / Customer / Project rows - each person's
		// leave days, and the group's total (the sum of its people, as in the Excel).
		// GROUP TOTAL HOURS (Dec 2026): the same rows also get Total hours (available) - each
		// person's own, and the group's = the sum of its people's, each person counted with their
		// full available hours in every department / customer / project they appear under.
		// Null when none of its people fill a timesheet.
		decimal LeaveOf(string? code) =>
			code is not null && employeeIdByCode.TryGetValue(code, out var leaveId) ? leaveByEmployee.GetValueOrDefault(leaveId) : 0m;
		decimal? AvailableOf(string? code) =>
			code is not null && employeeIdByCode.TryGetValue(code, out var personKey) && availableByEmployee.TryGetValue(personKey, out var personAvailable) ? personAvailable : null;
		List<ReportRollupRowDto> WithLeaves(List<ReportRollupRowDto> rows, IReadOnlyDictionary<string, decimal>? groupTotals = null) => rows
			.Select(r =>
			{
				// REPORT CLIENT LOCATION (Dec 2026): a client-location person's Total hours under a row are
				// their hours there (Total = Logged = Billable), so a project share isn't shown as < 100%.
				var people = r.Resources?.Select(e => e with { LeaveDays = LeaveOf(e.EmployeeCode), AvailableHours = e.ClientLocation ? e.TotalHours : AvailableOf(e.EmployeeCode) }).ToList();
				var withAvailable = people?.Where(e => e.AvailableHours is not null).ToList();
				return r with
				{
					Resources = people,
					LeaveDays = people?.Sum(e => e.LeaveDays ?? 0m) ?? 0m,
					// DEPARTMENT TOTAL HOURS (Dec 2026): departments use groupTotals (all their active people).
					AvailableHours = groupTotals is not null && groupTotals.TryGetValue(r.Key, out var groupTotal) ? groupTotal
						: withAvailable is { Count: > 0 } ? withAvailable.Sum(e => e.AvailableHours ?? 0m) : null,
				};
			})
			.ToList();
		deptWise = WithLeaves(deptWise, departmentTotalByName);
		accWise = WithLeaves(accWise);
		projWise = WithLeaves(projWise);

		return new ReportsSummaryDto(
			totalHours, totalBillable, totalPartialBillable, totalNonBillable,
			reportingIds.Count,
			contributions.Select(c => c.ProjectId).Concat(clientContributions.Where(c => c.ProjectId != 0).Select(c => c.ProjectId)).Distinct().Count(),
			contributions.Count,
			deptWise, accWise, projWise, resWise, taskWise,
			expectedIds.Count,
			totalAvailableHours,
			resourceProjectWise
		);
	}
}
