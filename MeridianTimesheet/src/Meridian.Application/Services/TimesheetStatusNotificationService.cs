using System.Globalization;
using System.Net;
using Meridian.Application.Common;
using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;

namespace Meridian.Application.Services;

/// <summary>
/// NOTIFY DRAFT / LEVEL 1 APPROVERS (Dec 2026): the admin's Notify buttons on
/// Team Compliance when the status filter is Draft or Pending L1. Statuses are
/// worked out again here (same as Team Compliance), so anyone who submitted or
/// was approved in the meantime is skipped. Same email sender, test group
/// (Common/NotifyTestGroup.cs) and never-notify list as the Not Started Notify.
/// </summary>
public class TimesheetStatusNotificationService(
	ITeamService teamService,
	IEmployeeRepository employeeRepository,
	IMasterDataRepository masterDataRepository,
	IEmailSender emailSender,
	TimesheetReminderSettings settings) : ITimesheetStatusNotificationService
{
	public const string DraftSubject = "Timesheet - Reminder: Please submit your timesheet";

	private static string WeekLabel(DateOnly weekStart) =>
		$"{weekStart.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} – {weekStart.AddDays(6).ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}";

	// ---------- Draft ----------

	public async Task<NotStartedNotifyResultDto> NotifyDraftAsync(DateOnly weekStart, IReadOnlyList<string> employeeCodes, CancellationToken ct = default)
	{
		var requested = employeeCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim())
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		var draft = (await teamService.GetComplianceForAllAsync(weekStart, ct))
			.Where(r => r.Status == "Draft")
			.Select(r => r.EmployeeCode)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		var employeesByCode = (await employeeRepository.GetAllAsync(ct)).ToDictionary(e => e.EmployeeCode, StringComparer.OrdinalIgnoreCase);
		var weekLabel = WeekLabel(weekStart);
		var items = new List<TimesheetReminderItemDto>();

		foreach (var code in requested.OrderBy(c => c))
		{
			ct.ThrowIfCancellationRequested();
			if (!employeesByCode.TryGetValue(code, out var employee) || !employee.IsActive) continue;
			var email = employee.Email?.Trim() ?? "";

			if (settings.IsExcluded(code)) { items.Add(new(code, employee.FullName, email, "Excluded")); continue; }
			if (!draft.Contains(code)) { items.Add(new(code, employee.FullName, email, "NoLongerDraft")); continue; }
			if (!NotifyTestGroup.Allows(code)) { items.Add(new(code, employee.FullName, email, "NotInTestGroup")); continue; }
			if (email.Length == 0) { items.Add(new(code, employee.FullName, email, "NoEmail")); continue; }

			try
			{
				var (html, text) = BuildDraftBody(employee.FullName, weekLabel);
				await emailSender.SendAsync(email, employee.FullName, DraftSubject, html, text, ct);
				items.Add(new(code, employee.FullName, email, "Sent"));
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				items.Add(new(code, employee.FullName, email, "Failed", ex.Message));
			}
		}

		return new NotStartedNotifyResultDto(weekStart, items.Count(i => i.Status == "Sent"), items);
	}

	private (string Html, string Text) BuildDraftBody(string fullName, string weekLabel)
	{
		var name = WebUtility.HtmlEncode(fullName);
		var week = WebUtility.HtmlEncode(weekLabel);
		// COLOURED EMAIL (Dec 2026) - kept for later. To use it: uncomment Common/EmailLayout.cs and
		// replace the "var html" below with these lines.
		// var html = EmailLayout.Build(
		// 	"Weekly timesheet reminder",
		// 	EmailLayout.Draft,
		// 	fullName,
		// 	"Week",
		// 	weekLabel,
		// 	"Draft – not submitted",
		// 	EmailLayout.P("Please review your entries and click <b>Submit</b> for Approval."),
		// 	settings.AppUrl);

		var html = $"""
			<div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2933;line-height:1.5">
			  <p>Dear {name},</p>
			  <p>Your timesheet for the week <b>{week}</b> is saved as <b>Draft</b> and has not been submitted yet.</p>
			  <p>Please review your entries and click <b>Submit</b> for Approval.</p>
			  {HtmlLink()}
			  <p>Regards,<br/>Carbynetech India Pvt Ltd</p>
			  <p style="font-size:12px;color:#6b7280">This is an automated email. Please do not reply to this email.</p>
			</div>
			""";
		var text = $"""
			Dear {fullName},

			Your timesheet for the week {weekLabel} is saved as Draft and has not been submitted yet.
			Please review your entries and click Submit for Approval.
			{TextLink()}

			Regards,
			Carbynetech India Pvt Ltd

			This is an automated email. Please do not reply to this email.
			""";
		return (html, text);
	}

	// ---------- Level 1 approvers ----------

	public async Task<IReadOnlyList<PendingLevel1ApproverDto>> GetPendingLevel1Async(DateOnly weekStart, CancellationToken ct = default)
	{
		var pending = (await teamService.GetComplianceForAllAsync(weekStart, ct)).Where(r => r.Status == "PendingL1").ToList();
		if (pending.Count == 0) return [];

		var employees = await employeeRepository.GetAllAsync(ct);
		var byCode = employees.ToDictionary(e => e.EmployeeCode, StringComparer.OrdinalIgnoreCase);
		var byId = employees.ToDictionary(e => e.EmployeeId);
		var deptById = (await masterDataRepository.GetDepartmentsAsync(ct)).ToDictionary(d => d.DepartmentId, d => d.Name);

		// Pending L1 always waits on the direct manager (Level 1 is skipped only
		// when the manager is at the top, and then the week goes straight to L2).
		return pending
			.Select(r => (Row: r, Manager: byCode.TryGetValue(r.EmployeeCode, out var e) && e.ManagerEmployeeId is int mid && byId.TryGetValue(mid, out var m) ? m : null))
			.Where(x => x.Manager is not null)
			.GroupBy(x => x.Manager!.EmployeeId)
			.Select(g =>
			{
				var m = g.First().Manager!;
				return new PendingLevel1ApproverDto(
					m.EmployeeCode,
					m.FullName,
					deptById.TryGetValue(m.DepartmentId, out var dn) ? dn : "—",
					settings.IsExcluded(m.EmployeeCode),
					g.Select(x => new PendingLevel1EmployeeDto(x.Row.EmployeeCode, x.Row.FullName, x.Row.TotalHours))
					 .OrderBy(x => x.FullName).ToList());
			})
			.OrderBy(a => a.ApproverName)
			.ToList();
	}

	public async Task<NotStartedNotifyResultDto> NotifyLevel1ApproversAsync(DateOnly weekStart, IReadOnlyList<string> approverCodes, CancellationToken ct = default, IReadOnlyList<string>? ccEmployeeCodes = null)
	{
		var requested = approverCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim())
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
		var pendingByApprover = (await GetPendingLevel1Async(weekStart, ct))
			.ToDictionary(a => a.ApproverCode, StringComparer.OrdinalIgnoreCase);
		var employeesByCode = (await employeeRepository.GetAllAsync(ct)).ToDictionary(e => e.EmployeeCode, StringComparer.OrdinalIgnoreCase);
		var weekLabel = WeekLabel(weekStart);
		var subject = $"Timesheet - Reminder: Timesheet approval pending (week {weekLabel})";
		var items = new List<TimesheetReminderItemDto>();

		foreach (var code in requested.OrderBy(c => c))
		{
			ct.ThrowIfCancellationRequested();
			if (!employeesByCode.TryGetValue(code, out var approver) || !approver.IsActive) continue;
			var email = approver.Email?.Trim() ?? "";

			if (settings.IsExcluded(code)) { items.Add(new(code, approver.FullName, email, "Excluded")); continue; }
			if (!pendingByApprover.TryGetValue(code, out var pending) || pending.Employees.Count == 0) { items.Add(new(code, approver.FullName, email, "NothingPending")); continue; }
			if (!NotifyTestGroup.Allows(code)) { items.Add(new(code, approver.FullName, email, "NotInTestGroup")); continue; }
			if (email.Length == 0) { items.Add(new(code, approver.FullName, email, "NoEmail")); continue; }

			try
			{
				var (html, text) = BuildApproverBody(approver.FullName, weekLabel, pending.Employees);
				// AUTO REMINDERS (Dec 2026): optional CC (never the approver themself).
				var cc = (ccEmployeeCodes ?? [])
					.Select(c => employeesByCode.GetValueOrDefault(c))
					.Where(e => e is { IsActive: true } && !string.IsNullOrWhiteSpace(e.Email) && e.EmployeeId != approver.EmployeeId)
					.Select(e => new EmailRecipient(e!.Email!.Trim(), e.FullName))
					.ToList();
				if (cc.Count > 0)
					await emailSender.SendWithCcAsync(email, approver.FullName, cc, subject, html, text, ct);
				else
					await emailSender.SendAsync(email, approver.FullName, subject, html, text, ct);
				items.Add(new(code, approver.FullName, email, "Sent"));
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				items.Add(new(code, approver.FullName, email, "Failed", ex.Message));
			}
		}

		return new NotStartedNotifyResultDto(weekStart, items.Count(i => i.Status == "Sent"), items);
	}

	private (string Html, string Text) BuildApproverBody(string fullName, string weekLabel, IReadOnlyList<PendingLevel1EmployeeDto> employees)
	{
		var name = WebUtility.HtmlEncode(fullName);
		var week = WebUtility.HtmlEncode(weekLabel);
		var count = employees.Count;
		var countText = count == 1 ? "1 timesheet" : $"{count} timesheets";
		var verb = count == 1 ? "is" : "are";
		// COLOURED EMAIL (Dec 2026) - kept for later. To use it: uncomment Common/EmailLayout.cs and
		// replace the "var html" below with these lines.
		// const string th = "padding:7px 10px;border-bottom:1px solid #e5e7eb";
		// const string td = "padding:7px 10px;border-bottom:1px solid #f0f1f3";
		// var tableRows = string.Concat(employees.Select(e =>
		// 	$"<tr><td style=\"{td}\">{WebUtility.HtmlEncode(e.FullName)}</td><td style=\"{td};color:#6b7280\">{WebUtility.HtmlEncode(e.EmployeeCode)}</td><td align=\"right\" style=\"{td}\">{e.TotalHours.ToString("0.0", CultureInfo.InvariantCulture)}</td></tr>"));
		// var table = $"""
		// 	<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="border-collapse:collapse;font-size:13px;margin:0 0 16px">
		// 	  <tr style="background:#f3f4f6"><th align="left" style="{th}">Employee</th><th align="left" style="{th}">Code</th><th align="right" style="{th}">Hours</th></tr>
		// 	  {tableRows}
		// 	</table>
		// 	""";
		// var html = EmailLayout.Build(
		// 	"Approval reminder",
		// 	EmailLayout.Approval,
		// 	fullName,
		// 	"Week",
		// 	weekLabel,
		// 	$"{countText} pending approval",
		// 	table + EmailLayout.P("Please review and approve them in <b>Level 1 Approvals</b>."),
		// 	settings.AppUrl);

		const string cell = "border:1px solid #e5e7eb;padding:5px 10px;text-align:left";
		var rows = string.Concat(employees.Select(e =>
			$"<tr><td style=\"{cell}\">{WebUtility.HtmlEncode(e.FullName)}</td><td style=\"{cell}\">{WebUtility.HtmlEncode(e.EmployeeCode)}</td><td style=\"{cell}\">{e.TotalHours.ToString("0.0", CultureInfo.InvariantCulture)}</td></tr>"));

		var html = $"""
			<div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2933;line-height:1.5">
			  <p>Dear {name},</p>
			  <p><b>{countText}</b> for the week <b>{week}</b> {verb} waiting for your approval:</p>
			  <table style="border-collapse:collapse;font-size:13px;margin:4px 0 12px">
			    <tr><th style="{cell};background:#f3f4f6">Employee</th><th style="{cell};background:#f3f4f6">Code</th><th style="{cell};background:#f3f4f6">Hours</th></tr>
			    {rows}
			  </table>
			  <p>Please review and approve them in <b>Level 1 Approvals</b>.</p>
			  {HtmlLink()}
			  <p>Regards,<br/>Carbynetech India Pvt Ltd</p>
			  <p style="font-size:12px;color:#6b7280">This is an automated email. Please do not reply to this email.</p>
			</div>
			""";

		var list = string.Join(Environment.NewLine, employees.Select(e => $"  - {e.FullName} ({e.EmployeeCode}): {e.TotalHours.ToString("0.0", CultureInfo.InvariantCulture)} h"));
		var text = $"""
			Dear {fullName},

			{countText} for the week {weekLabel} {verb} waiting for your approval:
			{list}

			Please review and approve them in Level 1 Approvals.
			{TextLink()}

			Regards,
			Carbynetech India Pvt Ltd

			This is an automated email. Please do not reply to this email.
			""";
		return (html, text);
	}

	// ---------- shared ----------

	private string HtmlLink() => string.IsNullOrWhiteSpace(settings.AppUrl)
		? ""
		: "<p><a href=\"" + WebUtility.HtmlEncode(settings.AppUrl) + "\">Open the Timesheet Application</a></p>";

	private string TextLink() => string.IsNullOrWhiteSpace(settings.AppUrl) ? "" : $"Open the Timesheet Application: {settings.AppUrl}";
}
