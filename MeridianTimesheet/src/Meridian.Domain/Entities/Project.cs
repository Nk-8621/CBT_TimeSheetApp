namespace Meridian.Domain.Entities;

public class Project
{
    public int ProjectId { get; set; }
    public int AccountId { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    /// <summary>Billable, NonBillable, or PartialBillable - same vocabulary as
    /// TimeEntry.Classification (see BillingClassificationRules). Applies to
    /// new task lines on this project by default; an employee can still
    /// override it per line.</summary>
    public string DefaultBillable { get; set; } = "Billable";
    public bool IsActive { get; set; } = true;

    /// <summary>PROJECT DATES (Nov 2026): user stories (and so hours) must fall
    /// inside these dates. Required for new projects; null on older projects
    /// until HR fills them in. EndDate null = no end yet.</summary>
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Drives which Modules/Tasks auto-generate for this project. Null
    /// only for projects created before this feature shipped.</summary>
    public int? ProjectTypeId { get; set; }

    /// <summary>PROJECT STAGE (Dec 2026): the project's current stage, set by
    /// admin - one of its ProjectType's stages. Optional; null on every
    /// project created before this feature.</summary>
    public int? ProjectStageId { get; set; }

    /// <summary>Free-text technology tag (e.g. "Digital IOT", "Analytics",
    /// "SAP Staffing", "MES") - no fixed list supplied, kept as free text.</summary>
    public string? ProjectTech { get; set; }

    /// <summary>Fixed, T&M, Consumption, NB-ValueAdd, NB-L&D, NB-Training,
    /// NB-Travel, or Others - enforced in the application layer, not a DB
    /// CHECK constraint (same convention as AccountType/RequestType).</summary>
    public string? BillingType { get; set; }

    public string? CustomerPO { get; set; }
    public string? Notes { get; set; }

    /// <summary>True for a project auto-created on the fly via the "Others"
    /// quick-add flow (Add Task Line) - missing a real Account/Code/BillingType
    /// until admin reviews and fills them in on the Master Data screen.</summary>
    public bool NeedsReview { get; set; }

    public int? ProjectLeadEmployeeId { get; set; }
    public int? ProjectManagerEmployeeId { get; set; }
    public int? DeliveryHeadEmployeeId { get; set; }

    public Account? Account { get; set; }
    public ProjectType? ProjectType { get; set; }
    public ProjectTypeStage? ProjectStage { get; set; }
    public Employee? ProjectLeadEmployee { get; set; }
    public Employee? ProjectManagerEmployee { get; set; }
    public Employee? DeliveryHeadEmployee { get; set; }
    public ICollection<Module> Modules { get; set; } = new List<Module>();
    public ICollection<EmployeeProjectAllocation> EmployeeAllocations { get; set; } = new List<EmployeeProjectAllocation>();
}
