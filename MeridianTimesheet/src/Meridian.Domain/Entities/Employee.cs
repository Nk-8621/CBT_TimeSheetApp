namespace Meridian.Domain.Entities;

public class Employee
{
    public int EmployeeId { get; set; }

    /// <summary>Real org ID, e.g. "CBT1000".</summary>
    public required string EmployeeCode { get; set; }
    public required string FullName { get; set; }
    public required string Initials { get; set; }

    public int DepartmentId { get; set; }
    public int LocationId { get; set; }

    /// <summary>Cleaned job title, grade stripped out (e.g. "Principal Engineer").</summary>
    public required string Designation { get; set; }

    /// <summary>E0-E6 / S1-S3. Null where source data had none.</summary>
    public string? Grade { get; set; }

    /// <summary>Original unparsed job title string, kept for audit/traceability.</summary>
    public required string JobTitleRaw { get; set; }

    /// <summary>Direct reporting manager — the real "Reports to" relationship, any depth.</summary>
    public int? ManagerEmployeeId { get; set; }

    public string? Email { get; set; }

    /// <summary>Populated on first Microsoft login; links to Entra ID.</summary>
    public Guid? EntraObjectId { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>CLIENT LOCATION (Dec 2026): works at a client location - no
    /// timesheet here, left out of Reports, Team Compliance, Effective Hours
    /// and reminder emails. Column added by "Claude outputs/55_add_client_location.sql".</summary>
    public bool IsAtClientLocation { get; set; }

    /// <summary>TEAM AND SKILLS (Dec 2026): optional, set by admins in Master Data. Team is
    /// the tech team inside the department (e.g. ".NET"); Skills is a comma-separated list
    /// (e.g. ".NET, React, SQL"). Columns added by "Claude outputs/61_add_employee_team_skills.sql".</summary>
    public string? Team { get; set; }
    public string? Skills { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }


    public Department? Department { get; set; }
    public Location? Location { get; set; }
    public Employee? Manager { get; set; }
    public ICollection<Employee> DirectReports { get; set; } = new List<Employee>();
    public ICollection<EmployeeRole> EmployeeRoles { get; set; } = new List<EmployeeRole>();
    public ICollection<EmployeeDepartment> EmployeeDepartments { get; set; } = new List<EmployeeDepartment>();
    public ICollection<EmployeeProjectAllocation> ProjectAllocations { get; set; } = new List<EmployeeProjectAllocation>();

	public string? PasswordHash { get; set; }
	public bool MustChangePassword { get; set; }
	public DateTime? LoginAccessGrantedAt { get; set; }
	public int? LoginAccessGrantedByEmployeeId { get; set; }
	public Employee? LoginAccessGrantedBy { get; set; }

	public bool IsExternal { get; set; }
	public int? PrimaryAccountId { get; set; }
	public Account? PrimaryAccount { get; set; }

	public DateTime? DeactivatedAt { get; set; }
	public int? DeactivatedByEmployeeId { get; set; }
	public Employee? DeactivatedBy { get; set; }
}
