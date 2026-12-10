namespace Meridian.Domain.Entities;

/// <summary>
/// LEAD BILLING-TYPE CHANGE (Dec 2026): one row each time someone changes the
/// billing type (classification / billing category) of an employee's project
/// allocation from Team Compliance > Projects. Table: Carbynetech_AllocationChangeLog
/// (script 59).
/// </summary>
public class AllocationChangeLog
{
	public int AllocationChangeLogId { get; set; }
	public int EmployeeId { get; set; }
	public int ProjectId { get; set; }
	public string OldClassification { get; set; } = "";
	public string? OldBillingCategory { get; set; }
	public string NewClassification { get; set; } = "";
	public string? NewBillingCategory { get; set; }
	public int ChangedByEmployeeId { get; set; }
	public DateTime ChangedAt { get; set; }
	public string? Reason { get; set; }

	public Employee? Employee { get; set; }
	public Project? Project { get; set; }
	public Employee? ChangedBy { get; set; }
}
