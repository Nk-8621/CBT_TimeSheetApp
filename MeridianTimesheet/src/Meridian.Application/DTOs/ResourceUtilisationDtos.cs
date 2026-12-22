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

/// <summary>Status: B, PB, NB, MX (mixed), OH (overhead) or NA (not allocated).
/// Projects = the person's project allocations that month and the type set on each.</summary>
public record ResourceUtilisationMonthDto(
	string Status,
	string Source,
	IReadOnlyList<ResourceUtilisationProjectDto> Projects,
	IReadOnlyList<string> Clients);

// BILLABLE CATEGORY (Dec 2026): AMS / T&M / FB set on a Billable allocation (null = not set).
public record ResourceUtilisationProjectDto(string ProjectName, string AccountName, string Classification, string? BillingCategory = null);
