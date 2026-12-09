using Meridian.Application.Common;
using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;

namespace Meridian.Application.Services;

/// <summary>
/// RESOURCE UTILISATION (Dec 2026): one status per person per month, worked out
/// from the timesheets only (no HR upload for now):
///   OH - the person's department is an overhead department (Common/OverheadDepartments.cs)
///   B / PB / NB - the classification with the most hours logged that month
///                 (a tie goes to the more billable one)
///   no status   - no hours logged that month, or a month still to come
/// Hours are counted on the day they were logged, so a week that spans two months
/// is split between them. Client = the accounts of the projects logged that month.
/// People at a client location (who don't fill timesheets) are left out, like on
/// Team Compliance and Effective Hours.
/// </summary>
public class ResourceUtilisationService(
	IEmployeeRepository employeeRepository,
	ITimeEntryRepository timeEntryRepository,
	IMasterDataRepository masterDataRepository) : IResourceUtilisationService
{
	private sealed class MonthTotals
	{
		public decimal Billable, Partial, NonBillable;
		public readonly HashSet<string> Clients = new(StringComparer.OrdinalIgnoreCase);
		public decimal Total => Billable + Partial + NonBillable;
	}

	public async Task<ResourceUtilisationReportDto> GetAsync(int year, CancellationToken ct = default)
	{
		var yearStart = new DateOnly(year, 1, 1);
		var yearEnd = new DateOnly(year, 12, 31);
		var today = DateOnly.FromDateTime(DateTime.Today);
		// Months after the current one have no status yet.
		var lastMonth = year < today.Year ? 12 : year > today.Year ? 0 : today.Month;

		var employees = (await employeeRepository.GetAllAsync(ct)).Where(e => !e.IsAtClientLocation).ToList();
		var departments = (await masterDataRepository.GetDepartmentsAsync(ct)).ToDictionary(d => d.DepartmentId);
		var accountNameById = (await masterDataRepository.GetAccountsAsync(ct)).ToDictionary(a => a.AccountId, a => a.Name);
		var accountByProject = (await masterDataRepository.GetProjectsAsync(ct)).ToDictionary(p => p.ProjectId, p => p.AccountId);

		// Every week that touches the year (the first Monday can fall in December before).
		var firstWeek = yearStart.AddDays(-(((int)yearStart.DayOfWeek + 6) % 7));
		var entries = await timeEntryRepository.GetForEmployeesAsync(employees.Select(e => e.EmployeeId).ToList(), firstWeek, yearEnd, ct);

		var totals = new Dictionary<(int EmployeeId, int Month), MonthTotals>();
		foreach (var entry in entries)
		{
			var hours = entry.HoursByDay;
			var client = accountByProject.TryGetValue(entry.ProjectId, out var accountId) && accountNameById.TryGetValue(accountId, out var name) ? name : null;
			for (var i = 0; i < 7; i++)
			{
				if (hours[i] <= 0) continue;
				var day = entry.WeekStartDate.AddDays(i);
				if (day.Year != year) continue;
				var key = (entry.EmployeeId, day.Month);
				if (!totals.TryGetValue(key, out var t)) totals[key] = t = new MonthTotals();
				switch (entry.Classification)
				{
					case "Billable": t.Billable += hours[i]; break;
					case "PartialBillable": t.Partial += hours[i]; break;
					default: t.NonBillable += hours[i]; break;
				}
				if (client is not null) t.Clients.Add(client);
			}
		}

		var rows = new List<ResourceUtilisationRowDto>();
		foreach (var employee in employees)
		{
			departments.TryGetValue(employee.DepartmentId, out var dept);
			var isOverhead = OverheadDepartments.Contains(dept?.Code);
			var hasHours = totals.Keys.Any(k => k.EmployeeId == employee.EmployeeId);
			// A deactivated person only shows for a year they actually logged hours in.
			if (!employee.IsActive && !hasHours) continue;

			var months = new ResourceUtilisationMonthDto?[12];
			for (var m = 1; m <= 12; m++)
			{
				if (m > lastMonth) continue;
				totals.TryGetValue((employee.EmployeeId, m), out var t);
				var clients = t?.Clients.OrderBy(c => c).ToList() ?? [];
				if (isOverhead)
				{
					months[m - 1] = new("OH", "Timesheet", t?.Billable ?? 0, t?.Partial ?? 0, t?.NonBillable ?? 0, clients);
					continue;
				}
				if (t is null || t.Total <= 0) continue;
				// Most hours wins; on a tie the more billable one.
				var status = t.Billable >= t.Partial && t.Billable >= t.NonBillable ? "B"
					: t.Partial >= t.NonBillable ? "PB"
					: "NB";
				months[m - 1] = new(status, "Timesheet", t.Billable, t.Partial, t.NonBillable, clients);
			}

			var yearClients = months.Where(x => x is not null).SelectMany(x => x!.Clients)
				.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList();
			rows.Add(new ResourceUtilisationRowDto(employee.EmployeeCode, employee.FullName, dept?.Name ?? "—", yearClients, months));
		}

		return new ResourceUtilisationReportDto(year, rows.OrderBy(r => r.FullName).ToList());
	}
}
