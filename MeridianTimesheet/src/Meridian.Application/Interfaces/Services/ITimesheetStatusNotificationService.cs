using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>NOTIFY DRAFT / LEVEL 1 APPROVERS (Dec 2026): admin's Notify buttons on
/// Team Compliance for the Draft and Pending L1 status filters.</summary>
public interface ITimesheetStatusNotificationService
{
	/// <summary>Emails the listed people whose timesheet for the week is still Draft.</summary>
	Task<NotStartedNotifyResultDto> NotifyDraftAsync(DateOnly weekStart, IReadOnlyList<string> employeeCodes, CancellationToken ct = default);

	/// <summary>Level 1 approvers with timesheets Pending L1 for the week.</summary>
	Task<IReadOnlyList<PendingLevel1ApproverDto>> GetPendingLevel1Async(DateOnly weekStart, CancellationToken ct = default);

	/// <summary>One email per listed Level 1 approver, listing what waits for them that week.
	/// ccEmployeeCodes (AUTO REMINDERS, Dec 2026): people copied on each email (not the approver themself).</summary>
	Task<NotStartedNotifyResultDto> NotifyLevel1ApproversAsync(DateOnly weekStart, IReadOnlyList<string> approverCodes, CancellationToken ct = default, IReadOnlyList<string>? ccEmployeeCodes = null);
}
