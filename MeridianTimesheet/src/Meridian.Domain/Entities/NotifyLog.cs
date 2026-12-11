namespace Meridian.Domain.Entities;

/// <summary>
/// LAST NOTIFIED (Dec 2026): one row per email sent from a Notify button on Team
/// Compliance. Kind: NotStarted, Draft or Level1 (Level 1 approvers). All emails
/// from one click share a BatchId. Table: Carbynetech_NotifyLog (script 60).
/// </summary>
public class NotifyLog
{
	public int NotifyLogId { get; set; }
	public Guid BatchId { get; set; }
	public required string Kind { get; set; }
	public DateOnly WeekStart { get; set; }
	public int EmployeeId { get; set; }          // who got the email
	public int? SentByEmployeeId { get; set; }   // who clicked Notify
	public DateTime SentAt { get; set; }

	public Employee? Employee { get; set; }
}
