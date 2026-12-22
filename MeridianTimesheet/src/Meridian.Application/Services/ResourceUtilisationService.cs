using Meridian.Application.Common;
using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;

namespace Meridian.Application.Services;

/// <summary>
/// RESOURCE UTILISATION (Dec 2026): one status per person per month, from the
/// type the admin set when allocating the person to each project
/// (Billable / Partial billable / Non-billable on the project allocation):
///   OH - the person's department is an overhead department (Common/OverheadDepartments.cs);
///        CS people count as OH only while they are not on a client (Customer) project
///   B / PB / NB - every project they are allocated to that month has that type
///   MX - allocated to projects of different types (Mixed)
///   NA - not allocated to any project that month (Not allocated)
///   no status - before the person / their allocations were added, or a month still to come
/// GO-LIVE (Dec 2026): statuses start from Nov 2026, when the app went live - every
/// earlier month shows no status. From then on each person's CURRENT allocations
/// are used for every month (the app keeps no allocation history), only while the
/// project runs (project start / end dates, when set).
/// HISTORY (Dec 2026): months before go-live (Jan-Oct 2026) come from HR's Resource
/// Assignment sheet, loaded once into Carbynetech_MonthlyBillingStatus (script 63) -
/// a blank month in the sheet shows no status. From Nov 2026 the allocations above.
/// Timesheet hours are not used.
/// CLIENT LOCATION (Dec 2026): people at a client location are counted as Billable (B)
/// every month, whatever their project allocations say.
/// </summary>
public class ResourceUtilisationService(
	IEmployeeRepository employeeRepository,
	IMasterDataRepository masterDataRepository) : IResourceUtilisationService
{
	private static string Code(string classification) => classification switch
	{
		"Billable" => "B",
		"PartialBillable" => "PB",
		_ => "NB",
	};

	/// <summary>First month with a status (the app's go-live month).</summary>
	public static readonly DateOnly DataStart = new(2026, 11, 1);

	public async Task<ResourceUtilisationReportDto> GetAsync(int year, CancellationToken ct = default)
	{
		var today = DateOnly.FromDateTime(DateTime.Today);
		var lastMonth = year < today.Year ? 12 : year > today.Year ? 0 : today.Month;

		// HISTORY (Dec 2026): month-wise statuses loaded from HR's sheet for this year.
		var history = (await employeeRepository.GetMonthlyBillingStatusesAsync(year, ct))
			.ToDictionary(s => (s.EmployeeId, s.Month), s => s.Status);
		var withHistory = history.Keys.Select(k => k.EmployeeId).ToHashSet();
		// Active people, plus anyone who has left but has a status in an earlier month.
		var employees = (await employeeRepository.GetAllAsync(ct)).Where(e => e.IsActive || withHistory.Contains(e.EmployeeId)).ToList();
		var departments = (await masterDataRepository.GetDepartmentsAsync(ct)).ToDictionary(d => d.DepartmentId);
		var accounts = await masterDataRepository.GetAccountsAsync(ct);
		var accountNameById = accounts.ToDictionary(a => a.AccountId, a => a.Name);
		var clientAccountIds = accounts.Where(a => a.AccountType == Meridian.Domain.Enums.AccountType.Customer).Select(a => a.AccountId).ToHashSet();
		var projects = await masterDataRepository.GetProjectsWithAllocationsAsync(ct);
		var allocationsByEmployee = projects
			.SelectMany(p => p.EmployeeAllocations.Select(a => (Project: p, Allocation: a)))
			.ToLookup(x => x.Allocation.EmployeeId);
		var accountByProject = projects.ToDictionary(p => p.ProjectId, p => p.AccountId);

		string AccountOf(int projectId) =>
			accountByProject.TryGetValue(projectId, out var accountId) && accountNameById.TryGetValue(accountId, out var name) ? name : "—";

		var rows = new List<ResourceUtilisationRowDto>();
		foreach (var employee in employees)
		{
			departments.TryGetValue(employee.DepartmentId, out var dept);
			var isOverhead = OverheadDepartments.Contains(dept?.Code);
			var overheadUnlessClient = OverheadDepartments.IsUnlessOnClientProject(dept?.Code);
			var addedOn = DateOnly.FromDateTime(employee.CreatedAt);
			var allocations = allocationsByEmployee[employee.EmployeeId].ToList();

			var months = new ResourceUtilisationMonthDto?[12];
			for (var m = 1; m <= 12; m++)
			{
				if (m > lastMonth) continue;
				var monthStart = new DateOnly(year, m, 1);
				var monthEnd = monthStart.AddMonths(1).AddDays(-1);
				// HISTORY (Dec 2026): before go-live, only the sheet's status (blank = no status).
				if (monthEnd < DataStart)
				{
					if (history.TryGetValue((employee.EmployeeId, m), out var sheetStatus))
						months[m - 1] = new(sheetStatus, "Excel", [], []);
					continue;
				}
				// Before go-live, or before the person was added to the app, there is nothing to show.
				if (monthEnd < DataStart || addedOn > monthEnd) continue;

				var active = allocations
					.Where(x => (x.Project.StartDate is not DateOnly s || s <= monthEnd)
						&& (x.Project.EndDate is not DateOnly e || e >= monthStart))
					.ToList();
				var projectsThisMonth = active
					.Select(x => new ResourceUtilisationProjectDto(x.Project.Name, AccountOf(x.Project.ProjectId), x.Allocation.Classification, x.Allocation.BillingCategory))
					.OrderBy(p => p.ProjectName).ToList();
				var clients = projectsThisMonth.Select(p => p.AccountName).Where(n => n != "—")
					.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n).ToList();

				string status;
				if (employee.IsAtClientLocation) status = "B";
				else if (isOverhead) status = "OH";
				else if (overheadUnlessClient && !active.Any(x => clientAccountIds.Contains(x.Project.AccountId))) status = "OH";
				else if (active.Count == 0) status = "NA";
				else
				{
					var types = active.Select(x => Code(x.Allocation.Classification)).Distinct().ToList();
					status = types.Count == 1 ? types[0] : "MX";
				}
				months[m - 1] = new(status, employee.IsAtClientLocation ? "ClientLocation" : "Allocation", projectsThisMonth, clients);
			}

			var yearClients = months.Where(x => x is not null).SelectMany(x => x!.Clients)
				.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList();
			rows.Add(new ResourceUtilisationRowDto(employee.EmployeeCode, employee.FullName, dept?.Name ?? "—", yearClients, months));
		}

		return new ResourceUtilisationReportDto(year, rows.OrderBy(r => r.FullName).ToList());
	}
}
