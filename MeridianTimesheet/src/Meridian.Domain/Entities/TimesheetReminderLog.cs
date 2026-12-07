namespace Meridian.Domain.Entities;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026): one row per reminder email
/// sent - an employee is reminded at most once for a given day, even if the
/// server restarts or the job runs again.</summary>
public class TimesheetReminderLog
{
    public int TimesheetReminderLogId { get; set; }
    public int EmployeeId { get; set; }

    /// <summary>The day that had no hours (the day before the email).</summary>
    public DateOnly ForDate { get; set; }

    public required string SentToEmail { get; set; }
    public DateTime SentAt { get; set; }

    public Employee? Employee { get; set; }
}
