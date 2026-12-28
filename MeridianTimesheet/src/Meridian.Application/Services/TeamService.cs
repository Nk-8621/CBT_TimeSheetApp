using Meridian.Application.DTOs;
using Meridian.Application.Exceptions;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Entities;
using Meridian.Domain.Enums;

namespace Meridian.Application.Services;

public class TeamService(
	IEmployeeRepository employeeRepository,
	ITimeEntryRepository timeEntryRepository,
	IWeekRecordRepository weekRecordRepository,
	IMasterDataRepository masterDataRepository,
	IDayTypeResolutionService dayTypeResolutionService,
	TimesheetReminderSettings reminderSettings) : ITeamService
{
	public async Task<IReadOnlyList<TeamComplianceRowDto>> GetComplianceForManagerAsync(string managerEmployeeCode, DateOnly weekStart, CancellationToken ct = default)
	{
		var manager = await employeeRepository.GetByCodeAsync(managerEmployeeCode, ct)
			?? throw new EntityNotFoundException(nameof(Employee), managerEmployeeCode);

		var reports = await employeeRepository.GetDirectReportsAsync(manager.EmployeeId, ct);
		return await BuildRowsAsync(reports, weekStart, ct);
	}

	public async Task<IReadOnlyList<TeamComplianceRowDto>> GetComplianceForAllAsync(DateOnly weekStart, CancellationToken ct = default)
	{
		var everyone = await employeeRepository.GetAllAsync(ct);
		return await BuildRowsAsync(everyone, weekStart, ct);
	}

	public async Task<int> GetClientLocationCountAsync(string? managerEmployeeCode, CancellationToken ct = default)
	{
		IReadOnlyList<Employee> people;
		if (managerEmployeeCode is null)
			people = await employeeRepository.GetAllAsync(ct);
		else
		{
			var manager = await employeeRepository.GetByCodeAsync(managerEmployeeCode, ct)
				?? throw new EntityNotFoundException(nameof(Employee), managerEmployeeCode);
			people = await employeeRepository.GetDirectReportsAsync(manager.EmployeeId, ct);
		}
		return people.Count(e => e.IsActive && e.IsAtClientLocation);
	}

	private async Task<IReadOnlyList<TeamComplianceRowDto>> BuildRowsAsync(IReadOnlyList<Employee> employees, DateOnly weekStart, CancellationToken ct)
	{
		var departments = await masterDataRepository.GetDepartmentsAsync(ct);
		var deptById = departments.ToDictionary(d => d.DepartmentId);

		// Everyone's lines and week records for this week in two queries,
		// rather than two queries per employee.
		var employeeIds = employees.Select(e => e.EmployeeId).ToList();
		var allEntries = await timeEntryRepository.GetForEmployeesAsync(employeeIds, weekStart, weekStart, ct);
		var entriesByEmployee = allEntries.ToLookup(e => e.EmployeeId);
		var allWeeks = await weekRecordRepository.GetForEmployeesAsync(employeeIds, weekStart, weekStart, ct);
		var weekByEmployee = allWeeks.ToDictionary(w => w.EmployeeId);

		// REPORTING MANAGER (Dec 2026): each manager looked up once.
		var managerNameById = new Dictionary<int, string>();
		foreach (var managerId in employees.Where(e => e.ManagerEmployeeId is not null).Select(e => e.ManagerEmployeeId!.Value).Distinct())
		{
			var manager = employees.FirstOrDefault(e => e.EmployeeId == managerId) ?? await employeeRepository.GetByIdAsync(managerId, ct);
			if (manager is not null) managerNameById[managerId] = manager.FullName;
		}

		var rows = new List<TeamComplianceRowDto>(employees.Count);
		foreach (var employee in employees)
		{
			var entries = entriesByEmployee[employee.EmployeeId].ToList();
			weekByEmployee.TryGetValue(employee.EmployeeId, out var week);
			// A deactivated employee only shows up for a week they actually have
			// data in (e.g. looking back at a week before they left) - otherwise
			// they'd sit in every future week's "logged nothing" warning forever.
			if (!employee.IsActive && entries.Count == 0 && week is null) continue;
			// CLIENT LOCATION (Dec 2026): not part of Team Compliance.
			if (employee.IsAtClientLocation) continue;
			var dayTypeDtos = await dayTypeResolutionService.ResolveWeekAsync(employee.EmployeeId, weekStart, ct);

			var dailyHours = new decimal[7];
			for (var i = 0; i < 7; i++)
				dailyHours[i] = entries.Sum(e => e.HoursByDay[i]);

			var total = dailyHours.Sum();
			var billable = entries.Where(e => e.Classification == "Billable").Sum(e => e.TotalHours);
			var partialBillable = entries.Where(e => e.Classification == "PartialBillable").Sum(e => e.TotalHours);
			var nonBillable = entries.Where(e => e.Classification == "NonBillable").Sum(e => e.TotalHours);
			var capacity = dayTypeDtos.Sum(d => d.CapacityHours);
			var hasLogged = entries.Count > 0;
			var status = !hasLogged && week is null ? "NotStarted" : (week?.Status ?? WeekStatus.Draft).ToString();
			var departmentName = deptById.TryGetValue(employee.DepartmentId, out var dept) ? dept.Name : "—";

			rows.Add(new TeamComplianceRowDto(
				employee.EmployeeCode, employee.FullName, employee.Designation, departmentName,
				status, total, hasLogged,
				dailyHours, dayTypeDtos.Select(d => d.DayType).ToArray(),
				dayTypeDtos.Select(d => d.RequestType).ToArray(), capacity,
				billable, partialBillable, nonBillable,
				reminderSettings.IsExcluded(employee.EmployeeCode),
				employee.ManagerEmployeeId is int mid && managerNameById.TryGetValue(mid, out var managerName) ? managerName : null,
				employee.Team, employee.Skills // TEAM AND SKILLS (Dec 2026)
			));
		}
		return rows.OrderBy(r => r.FullName).ToList();
	}
}