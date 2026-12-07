using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>NOTIFY NOT STARTED (Dec 2026): the admin's "Notify" button on Team
/// Compliance - emails everyone whose timesheet for a week is Not Started.</summary>
public interface INotStartedNotificationService
{
	/// <param name="weekStart">Monday of the week shown on Team Compliance.</param>
	/// <param name="employeeCodes">The people listed in the confirmation box. Only those
	/// who are still Not Started for that week are emailed.</param>
	Task<NotStartedNotifyResultDto> NotifyAsync(DateOnly weekStart, IReadOnlyList<string> employeeCodes, CancellationToken ct = default);
}
