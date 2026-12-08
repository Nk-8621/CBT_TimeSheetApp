namespace Meridian.Application.DTOs;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026): result of one run.
/// Status: "Sent", "WouldSend" (preview), "AlreadySent", "Failed".</summary>
public record TimesheetReminderResultDto(
	DateOnly ForDate,
	bool Preview,
	int EmployeesChecked,
	IReadOnlyList<TimesheetReminderItemDto> Reminders);

public record TimesheetReminderItemDto(string EmployeeCode, string FullName, string Email, string Status, string? Error = null);

/// <summary>NOTIFY NOT STARTED (Dec 2026): result of the admin's Notify button.
/// Item status: "Sent", "Failed", "NoEmail", "NotInTestGroup", "NoLongerNotStarted", "Excluded".</summary>
public record NotStartedNotifyResultDto(
	DateOnly WeekStart,
	int SentCount,
	IReadOnlyList<TimesheetReminderItemDto> Items);

public record NotStartedNotifyRequestDto(IReadOnlyList<string> EmployeeCodes);
