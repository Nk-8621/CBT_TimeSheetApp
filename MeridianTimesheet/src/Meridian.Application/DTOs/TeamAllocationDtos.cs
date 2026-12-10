namespace Meridian.Application.DTOs;

/// <summary>LEAD BILLING-TYPE CHANGE (Dec 2026): Team Compliance > Projects.</summary>
public record TeamAllocationAccessDto(bool CanEdit, bool AllEmployees);

public record TeamAllocationDto(int ProjectId, string ProjectCode, string ProjectName, string AccountName, string Classification, string? BillingCategory);

public record TeamAllocationChangeDto(string ProjectName, string OldClassification, string? OldBillingCategory,
	string NewClassification, string? NewBillingCategory, string ChangedByName, DateTime ChangedAt, string? Reason);

public record TeamAllocationsDto(string EmployeeCode, string FullName, string DepartmentName,
	IReadOnlyList<TeamAllocationDto> Allocations, IReadOnlyList<TeamAllocationChangeDto> RecentChanges);

public record TeamAllocationUpdateItemDto(int ProjectId, string Classification, string? BillingCategory);

public record TeamAllocationUpdateRequestDto(IReadOnlyList<TeamAllocationUpdateItemDto> Changes, string? Reason);
