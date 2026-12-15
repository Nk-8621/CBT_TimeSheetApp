namespace Meridian.Application.DTOs;

public record EmployeeDto(
    int Id,
    string EmployeeCode,
    string FullName,
    string Initials,
    int DepartmentId,
    int LocationId,
    string Designation,
    string? Grade,
    int? ManagerEmployeeId,
    string? ManagerName,
	bool IsActive,
	int? PrimaryAccountId = null,
	string? Email = null,
	bool IsAtClientLocation = false, // CLIENT LOCATION (Dec 2026)
	string? WelcomeEmail = null // WELCOME EMAIL (Dec 2026): set only on the create response
);

public record RoleDto(string Code, string Name, IReadOnlyList<string> AllowedNavKeys);


