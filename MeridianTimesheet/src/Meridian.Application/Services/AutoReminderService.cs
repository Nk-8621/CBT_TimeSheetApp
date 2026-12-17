using System.Globalization;
using System.Net;
using Meridian.Application.Common;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Entities;

namespace Meridian.Application.Services;

/// <summary>
/// AUTO REMINDERS (Dec 2026). Run on a schedule by Meridian.Api's
/// TimesheetReminderHostedService (times and days in the "TimesheetReminder"
/// section of appsettings.json):
///   * Employees whose CURRENT week is Not Started get the same email as the
///     Notify button (Tue-Sat, 11:00 and 16:00 by default). Logged as kind
///     "NotStarted", so "Last notified" on Team Compliance shows it too.
///   * Each Level 1 approver gets one email listing their direct reports whose
///     PREVIOUS week is Not Started or Draft, with Common/ApproverReminderCc.cs
///     in CC (Tue-Sat, 11:00 by default). Logged as kind "ApproverPending".
///   * DRAFT: employees whose week is still Draft get the Draft Notify email -
///     Monday 10:00 for the previous week, Friday 15:00 for the current week.
///     Logged as kind "Draft".
///   * LEVEL 1 PENDING: each Level 1 approver gets the Level 1 Notify email for
///     the previous week's Pending L1 timesheets, CC Common/ApproverReminderCc.cs
///     (Mon-Sat 10:00 by default). Logged as kind "Level1".
///   * LEVEL 1 PENDING, CURRENT WEEK: the same for the current week's Pending L1
///     timesheets, Friday 16:00 and Saturday 10:00 by default.
/// Same rules as Notify: never-notify list, test group, client-location staff
/// left out. Automatic sends are logged with no sender, which is how a slot that
/// was already sent (e.g. before a restart) is recognised.
/// </summary>
public class AutoReminderService(
	ITeamService teamService,
	INotStartedNotificationService notStartedNotificationService,
	ITimesheetStatusNotificationService statusNotificationService,
	INotifyLogService notifyLogService,
	INotifyLogRepository notifyLogRepository,
	IEmployeeRepository employeeRepository,
	IEmailSender emailSender,
	TimesheetReminderSettings settings) : IAutoReminderService
{
	public const string ApproverKind = "ApproverPending";
	/// <summary>e.g. "Timesheet - Pending timesheets: 07 Dec – 13 Dec 2026" (the start date
	/// shows its year only when the week runs into a new year).</summary>
	public static string ApproverSubject(DateOnly weekStart)
	{
		var end = weekStart.AddDays(6);
		var startFormat = weekStart.Year == end.Year ? "dd MMM" : "dd MMM yyyy";
		return $"Timesheet - Pending timesheets: {weekStart.ToString(startFormat, CultureInfo.InvariantCulture)} – {end.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}";
	}

	private static DateOnly MondayOf(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

	private async Task<bool> AlreadySentAsync(string kind, DateOnly weekStart, DateTime slotStartUtc, CancellationToken ct) =>
		(await notifyLogRepository.GetForWeekAsync(kind, weekStart, ct))
			.Any(l => l.SentByEmployeeId is null && l.SentAt >= slotStartUtc);

	public async Task<int?> RemindNotStartedAsync(DateOnly today, DateTime slotStartUtc, CancellationToken ct = default)
	{
		var weekStart = MondayOf(today);
		if (await AlreadySentAsync("NotStarted", weekStart, slotStartUtc, ct)) return null;

		var codes = (await teamService.GetComplianceForAllAsync(weekStart, ct))
			.Where(r => r.Status == "NotStarted" && !r.ExcludedFromNotify)
			.Select(r => r.EmployeeCode)
			.ToList();
		if (codes.Count == 0) return 0;

		// Same email and the same checks as the Notify button.
		var result = await notStartedNotificationService.NotifyAsync(weekStart, codes, ct);
		var sent = result.Items.Where(i => i.Status == "Sent").Select(i => i.EmployeeCode).ToList();
		await notifyLogService.RecordAsync("NotStarted", weekStart, sentByCode: null, sent, ct);
		return sent.Count;
	}

	public async Task<int?> RemindDraftAsync(DateOnly weekStart, DateTime slotStartUtc, CancellationToken ct = default)
	{
		if (await AlreadySentAsync("Draft", weekStart, slotStartUtc, ct)) return null;

		var codes = (await teamService.GetComplianceForAllAsync(weekStart, ct))
			.Where(r => r.Status == "Draft" && !r.ExcludedFromNotify)
			.Select(r => r.EmployeeCode)
			.ToList();
		if (codes.Count == 0) return 0;

		// Same email and the same checks as the Draft Notify button.
		var result = await statusNotificationService.NotifyDraftAsync(weekStart, codes, ct);
		var sent = result.Items.Where(i => i.Status == "Sent").Select(i => i.EmployeeCode).ToList();
		await notifyLogService.RecordAsync("Draft", weekStart, sentByCode: null, sent, ct);
		return sent.Count;
	}

	public async Task<int?> RemindLevel1PendingAsync(DateOnly today, DateTime slotStartUtc, CancellationToken ct = default, bool currentWeek = false)
	{
		var weekStart = currentWeek ? MondayOf(today) : MondayOf(today).AddDays(-7); // this week, or the previous week
		if (await AlreadySentAsync("Level1", weekStart, slotStartUtc, ct)) return null;

		var approvers = (await statusNotificationService.GetPendingLevel1Async(weekStart, ct))
			.Where(a => !a.ExcludedFromNotify && a.Employees.Count > 0)
			.Select(a => a.ApproverCode)
			.ToList();
		if (approvers.Count == 0) return 0;

		// Same email and the same checks as the Level 1 Notify button, with CC.
		var result = await statusNotificationService.NotifyLevel1ApproversAsync(weekStart, approvers, ct, ApproverReminderCc.EmployeeCodes);
		var sent = result.Items.Where(i => i.Status == "Sent").Select(i => i.EmployeeCode).ToList();
		await notifyLogService.RecordAsync("Level1", weekStart, sentByCode: null, sent, ct);
		return sent.Count;
	}

	public async Task<int?> SendApproverListsAsync(DateOnly today, DateTime slotStartUtc, CancellationToken ct = default)
	{
		var weekStart = MondayOf(today).AddDays(-7); // previous week
		if (await AlreadySentAsync(ApproverKind, weekStart, slotStartUtc, ct)) return null;

		var pending = (await teamService.GetComplianceForAllAsync(weekStart, ct))
			.Where(r => (r.Status == "NotStarted" || r.Status == "Draft") && !r.ExcludedFromNotify)
			.ToList();
		if (pending.Count == 0) return 0;

		var everyone = await employeeRepository.GetAllAsync(ct);
		var byCode = everyone.ToDictionary(e => e.EmployeeCode, StringComparer.OrdinalIgnoreCase);
		var byId = everyone.ToDictionary(e => e.EmployeeId);
		var cc = ApproverReminderCc.EmployeeCodes
			.Select(c => byCode.GetValueOrDefault(c))
			.Where(e => e is { IsActive: true } && !string.IsNullOrWhiteSpace(e.Email))
			.Select(e => e!)
			.ToList();

		var weekLabel = $"{weekStart.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} – {weekStart.AddDays(6).ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}";
		var emailed = new List<string>();

		var teams = pending
			.Where(r => byCode.ContainsKey(r.EmployeeCode) && byCode[r.EmployeeCode].ManagerEmployeeId is int)
			.GroupBy(r => byCode[r.EmployeeCode].ManagerEmployeeId!.Value);

		foreach (var team in teams)
		{
			ct.ThrowIfCancellationRequested();
			if (!byId.TryGetValue(team.Key, out var approver)) continue;
			if (!approver.IsActive || string.IsNullOrWhiteSpace(approver.Email)) continue;
			if (settings.IsExcluded(approver.EmployeeCode) || !NotifyTestGroup.Allows(approver.EmployeeCode)) continue;

			var rows = team
				.OrderBy(r => r.Status == "NotStarted" ? 0 : 1)
				.ThenBy(r => r.FullName)
				.ToList();
			var ccForThis = cc
				.Where(c => c.EmployeeId != approver.EmployeeId)
				.Select(c => new EmailRecipient(c.Email!.Trim(), c.FullName))
				.ToList();
			var (html, text) = BuildApproverBody(approver, weekLabel, rows);
			try
			{
				await emailSender.SendWithCcAsync(approver.Email!.Trim(), approver.FullName, ccForThis, ApproverSubject(weekStart), html, text, ct);
				emailed.Add(approver.EmployeeCode);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				// One failed approver does not stop the others.
			}
		}

		await notifyLogService.RecordAsync(ApproverKind, weekStart, sentByCode: null, emailed, ct);
		return emailed.Count;
	}

	private (string Html, string Text) BuildApproverBody(Employee approver, string weekLabel, IReadOnlyList<DTOs.TeamComplianceRowDto> rows)
	{
		static string H(string? s) => WebUtility.HtmlEncode(s ?? "");
		static string Label(string status) => status == "NotStarted" ? "Not Started" : "Draft (not submitted)";
		const string cell = "padding:6px 14px;border:1px solid #e5e7eb;text-align:left";
		var url = settings.AppUrl;
		var link = string.IsNullOrWhiteSpace(url)
			? ""
			: "<p><a href=\"" + H(url) + "\">Open the Timesheet Application</a></p>";

		var tableRows = string.Concat(rows.Select(r =>
			$"<tr><td style=\"{cell}\">{H(r.FullName)}</td><td style=\"{cell}\">{H(r.EmployeeCode)}</td><td style=\"{cell}\">{H(r.DepartmentName)}</td>" +
			$"<td style=\"{cell}\"><b style=\"color:{(r.Status == "NotStarted" ? "#b42318" : "#b54708")}\">{H(Label(r.Status))}</b></td></tr>"));

		var html = $"""
			<div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2933;line-height:1.5">
			  <p>Dear {H(approver.FullName)},</p>
			  <p>The following members of your team have not submitted their timesheet for the week <b>{H(weekLabel)}</b>:</p>
			  <table style="border-collapse:collapse;font-size:14px;margin:4px 0 10px">
			    <tr style="background:#f3f4f6"><th style="{cell}">Employee</th><th style="{cell}">Code</th><th style="{cell}">Department</th><th style="{cell}">Status</th></tr>
			    {tableRows}
			  </table>
			  <p>We request you to follow up with the team members listed above and ensure their timesheets for the week are completed and submitted for approval at the earliest.</p>
			  {link}
			  <p>Regards,<br/>Carbynetech India Pvt Ltd</p>
			  <p style="font-size:12px;color:#6b7280">This is an automated email. Please do not reply to this email.</p>
			</div>
			""";

		var lines = string.Join("\n", rows.Select(r => $"  - {r.FullName} ({r.EmployeeCode}), {r.DepartmentName}: {Label(r.Status)}"));
		var text = $"""
			Dear {approver.FullName},

			The following members of your team have not submitted their timesheet for the week {weekLabel}:
			{lines}

			We request you to follow up with the team members listed above and ensure their timesheets for the week are completed and submitted for approval at the earliest.
			{(string.IsNullOrWhiteSpace(url) ? "" : $"Open the Timesheet Application: {url}")}

			Regards,
			Carbynetech India Pvt Ltd

			This is an automated email. Please do not reply to this email.
			""";
		return (html, text);
	}
}
