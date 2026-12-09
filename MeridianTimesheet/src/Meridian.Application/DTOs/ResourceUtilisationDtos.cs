namespace Meridian.Application.DTOs;

/// <summary>RESOURCE UTILISATION (Dec 2026): Insights > Resource Utilisation.</summary>
public record ResourceUtilisationReportDto(int Year, IReadOnlyList<ResourceUtilisationRowDto> Rows);

/// <summary>One person; Months has 12 entries (Jan..Dec), null = no status that month.</summary>
public record ResourceUtilisationRowDto(
	string EmployeeCode,
	string FullName,
	string DepartmentName,
	IReadOnlyList<string> Clients,
	IReadOnlyList<ResourceUtilisationMonthDto?> Months);

/// <summary>Status: B, PB, NB or OH. Hours are the month's timesheet hours by classification.</summary>
public record ResourceUtilisationMonthDto(
	string Status,
	string Source,
	decimal BillableHours,
	decimal PartialHours,
	decimal NonBillableHours,
	IReadOnlyList<string> Clients);
