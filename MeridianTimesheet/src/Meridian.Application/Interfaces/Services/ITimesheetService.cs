using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;


/// <summary>Owns everything about a single employee's single week: the logged
/// entries, day types, and the aggregate totals derived from them. Submission/
/// approval workflow is a separate concern — see IWeekApprovalService.</summary>
public interface ITimesheetService
{
	Task<WeekSummaryDto> GetWeekAsync(string employeeCode, DateOnly weekStartDate, CancellationToken ct = default);

	/// <summary>Every week this employee has logged time in, newest first —
	/// backs the "My Timesheets" history screen.</summary>
	Task<IReadOnlyList<WeekHistoryItemDto>> GetHistoryAsync(string employeeCode, CancellationToken ct = default);

	Task<TimeEntryDto> AddEntryAsync(string employeeCode, DateOnly weekStartDate, CreateTimeEntryRequest request, CancellationToken ct = default);

	/// <summary>Adds a task under one of the employee's user stories: the task
	/// name plus hours per day. Project comes from the story; Module and Task
	/// are the project's "General" pair. Same rules as AddEntryAsync.</summary>
	Task<TimeEntryDto> AddStoryTaskAsync(string employeeCode, DateOnly weekStartDate, CreateStoryTaskRequest request, CancellationToken ct = default);
	Task<TimeEntryDto> UpdateEntryAsync(int timeEntryId, UpdateTimeEntryRequest request, CancellationToken ct = default);
	Task RemoveEntryAsync(int timeEntryId, CancellationToken ct = default);

	/// <summary>The EmployeeCode that owns this time entry, or null if the entry
	/// doesn't exist - lets the controller apply the same "your own data, or
	/// Admin" check to the by-id Update/Remove endpoints that every other
	/// timesheet endpoint applies via the employeeCode in its route.</summary>
	Task<string?> GetEntryOwnerCodeAsync(int timeEntryId, CancellationToken ct = default);

	Task<DayTypeDto> SetDayTypeAsync(string employeeCode, DateOnly date, string dayType, CancellationToken ct = default);

	/// <summary>Copies last week's distinct (module, task) lines forward with hours
	/// blanked out. Returns how many new lines were added (duplicates are skipped).</summary>
	Task<int> CopyLastWeekAsync(string employeeCode, DateOnly weekStartDate, CancellationToken ct = default);

	/// <summary>MY TIMESHEET DOWNLOAD (Dec 2026): the week as an Excel file -
	/// Client | Project | Task name | Billable type | Mon..Sun.</summary>
	Task<byte[]> ExportWeekAsync(string employeeCode, DateOnly weekStartDate, CancellationToken ct = default);
}

