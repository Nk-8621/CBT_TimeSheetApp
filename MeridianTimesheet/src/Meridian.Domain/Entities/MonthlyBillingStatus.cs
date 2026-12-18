namespace Meridian.Domain.Entities;

/// <summary>
/// RESOURCE UTILISATION HISTORY (Dec 2026): a person's billing type for one month,
/// loaded once from HR's Resource Assignment sheet for the months before the app
/// went live (Jan-Oct 2026). Status is B / PB / NB / OH.
/// </summary>
public class MonthlyBillingStatus
{
	public int MonthlyBillingStatusId { get; set; }
	public int EmployeeId { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public required string Status { get; set; }
	public string Source { get; set; } = "Excel";
	public DateTime ImportedAt { get; set; }

	public Employee? Employee { get; set; }
}
