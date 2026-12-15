namespace Meridian.Application.Interfaces.Services;

/// <summary>AUTO REMINDERS (Dec 2026): the scheduled Not Started reminders
/// (run by Meridian.Api's TimesheetReminderHostedService).</summary>
public interface IAutoReminderService
{
	/// <summary>Emails everyone whose current week is Not Started. Returns how many
	/// were emailed, or null when this slot was already sent (e.g. before a restart).</summary>
	Task<int?> RemindNotStartedAsync(DateOnly today, DateTime slotStartUtc, CancellationToken ct = default);

	/// <summary>Emails each Level 1 approver the list of their team members whose
	/// previous week is Not Started or Draft. Returns how many approvers were
	/// emailed, or null when today's lists were already sent.</summary>
	Task<int?> SendApproverListsAsync(DateOnly today, DateTime slotStartUtc, CancellationToken ct = default);

	/// <summary>DRAFT REMINDERS (Dec 2026): emails everyone whose timesheet for the week
	/// starting weekStart is still Draft (same email as the Draft Notify button).
	/// Returns how many were emailed, or null when this slot was already sent.</summary>
	Task<int?> RemindDraftAsync(DateOnly weekStart, DateTime slotStartUtc, CancellationToken ct = default);
}
