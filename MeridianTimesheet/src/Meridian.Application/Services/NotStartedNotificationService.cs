using System.Net;
using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;

namespace Meridian.Application.Services;

/// <summary>
/// NOTIFY NOT STARTED (Dec 2026): the admin's "Notify" button on Team
/// Compliance (shown when the status filter is Not Started). Emails each
/// listed person whose week is still Not Started - the status is worked out
/// again here, the same way Team Compliance does, so someone who started
/// in the meantime is skipped. Uses the same email sender and test group
/// (Common/NotifyTestGroup.cs) as the daily reminder.
/// </summary>
public class NotStartedNotificationService(
	ITeamService teamService,
	IEmployeeRepository employeeRepository,
	IEmailSender emailSender,
	TimesheetReminderSettings settings) : INotStartedNotificationService
{
	public async Task<NotStartedNotifyResultDto> NotifyAsync(DateOnly weekStart, IReadOnlyList<string> employeeCodes, CancellationToken ct = default)
	{
		var requested = employeeCodes
			.Where(c => !string.IsNullOrWhiteSpace(c))
			.Select(c => c.Trim())
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		var notStarted = (await teamService.GetComplianceForAllAsync(weekStart, ct))
			.Where(r => r.Status == "NotStarted")
			.Select(r => r.EmployeeCode)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		var employeesByCode = (await employeeRepository.GetAllAsync(ct))
			.ToDictionary(e => e.EmployeeCode, StringComparer.OrdinalIgnoreCase);

		var weekLabel = $"{weekStart:dd MMM yyyy} – {weekStart.AddDays(6):dd MMM yyyy}";
		var items = new List<TimesheetReminderItemDto>();

		foreach (var code in requested.OrderBy(c => c))
		{
			ct.ThrowIfCancellationRequested();
			if (!employeesByCode.TryGetValue(code, out var employee) || !employee.IsActive) continue;

			var email = employee.Email?.Trim() ?? "";
			if (settings.IsExcluded(code))
			{
				items.Add(new(code, employee.FullName, email, "Excluded")); // NEVER NOTIFY list
				continue;
			}
			if (!notStarted.Contains(code))
			{
				items.Add(new(code, employee.FullName, email, "NoLongerNotStarted"));
				continue;
			}
			if (!Meridian.Application.Common.NotifyTestGroup.Allows(code))
			{
				items.Add(new(code, employee.FullName, email, "NotInTestGroup"));
				continue;
			}
			if (email.Length == 0)
			{
				items.Add(new(code, employee.FullName, email, "NoEmail"));
				continue;
			}

			try
			{
				var (html, text) = BuildBody(employee.FullName, weekLabel);
				await emailSender.SendAsync(email, employee.FullName, TimesheetReminderService.Subject, html, text, ct);
				items.Add(new(code, employee.FullName, email, "Sent"));
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				items.Add(new(code, employee.FullName, email, "Failed", ex.Message));
			}
		}

		return new NotStartedNotifyResultDto(weekStart, items.Count(i => i.Status == "Sent"), items);
	}

	private (string Html, string Text) BuildBody(string fullName, string weekLabel)
	{
		var name = WebUtility.HtmlEncode(fullName);
		var week = WebUtility.HtmlEncode(weekLabel);
		var url = settings.AppUrl;
		var link = string.IsNullOrWhiteSpace(url)
			? ""
			: "<p><a href=\"" + WebUtility.HtmlEncode(url) + "\">Open the Timesheet Application</a></p>";

		// COLOURED EMAIL (Dec 2026) - kept for later. To use it: uncomment Common/EmailLayout.cs and
		// replace the "var html" below with these lines.
		// var html = Meridian.Application.Common.EmailLayout.Build(
		// 	"Weekly timesheet reminder",
		// 	Meridian.Application.Common.EmailLayout.NotStarted,
		// 	fullName,
		// 	"Week",
		// 	weekLabel,
		// 	"Not Started",
		// 	Meridian.Application.Common.EmailLayout.P("Please add your tasks for the week and submit it for approval.")
		// 	+ Meridian.Application.Common.EmailLayout.P("If you were on leave, please set those days to Leave in your timesheet."),
		// 	url);

		var html = $"""
			<div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2933;line-height:1.5">
			  <p>Dear {name},</p>
			  <p>Your timesheet for the week <b>{week}</b> is <b>Not Started</b>.</p>
			  <p>Please add your tasks for the week and submit it for approval.</p>
			  {link}
			  <p>If you were on leave, please set those days to Leave in your timesheet.</p>
			  <p>Regards,<br/>Carbynetech India Pvt Ltd</p>
			  <p style="font-size:12px;color:#6b7280">This is an automated email. Please do not reply to this email.</p>
			</div>
			""";

		var text = $"""
			Dear {fullName},

			Your timesheet for the week {weekLabel} is Not Started.
			Please add your tasks for the week and submit it for approval.
			{(string.IsNullOrWhiteSpace(url) ? "" : $"Open the Timesheet Application: {url}")}

			If you were on leave, please set those days to Leave in your timesheet.

			Regards,
			Carbynetech India Pvt Ltd

			This is an automated email. Please do not reply to this email.
			""";
		return (html, text);
	}
}
