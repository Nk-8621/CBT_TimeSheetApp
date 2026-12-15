using System.Net;
using Meridian.Application.Common;
using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;

namespace Meridian.Application.Services;

/// <summary>
/// WELCOME EMAIL (Dec 2026): sent once, right after an admin adds an employee
/// in Master Data. Uses the same email sender, app link and test group
/// (Common/NotifyTestGroup.cs) as the timesheet emails. A failed email never
/// undoes the create - the admin is told and the employee stays saved.
/// </summary>
public class WelcomeEmailService(
	IEmailSender emailSender,
	IMasterDataRepository masterDataRepository,
	TimesheetReminderSettings settings) : IWelcomeEmailService
{
	public const string Subject = "Welcome to Carbynetech – your Timesheet account is ready";

	public async Task<string> SendAsync(EmployeeDto employee, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(employee.Email)) return "NoEmail";
		if (!emailSender.IsConfigured) return "NotConfigured";
		if (!NotifyTestGroup.Allows(employee.EmployeeCode)) return "NotInTestGroup";

		try
		{
			var department = (await masterDataRepository.GetDepartmentByIdAsync(employee.DepartmentId, ct))?.Name ?? "";
			var (html, text) = BuildBody(employee, department);
			await emailSender.SendAsync(employee.Email, employee.FullName, Subject, html, text, ct);
			return "Sent";
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			return "Failed";
		}
	}

	private (string Html, string Text) BuildBody(EmployeeDto e, string department)
	{
		static string H(string? s) => WebUtility.HtmlEncode(s ?? "");
		var url = settings.AppUrl;
		var link = string.IsNullOrWhiteSpace(url)
			? ""
			: "<p><a href=\"" + H(url) + "\">Open the Timesheet Application</a></p>";
		var row = (string label, string? value) => string.IsNullOrWhiteSpace(value)
			? ""
			: $"<tr><td style=\"padding:3px 14px 3px 0;color:#6b7280\">{label}</td><td style=\"padding:3px 0\"><b>{H(value)}</b></td></tr>";

		var html = $"""
			<div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2933;line-height:1.5">
			  <p>Dear {H(e.FullName)},</p>
			  <p><b>Welcome to Carbynetech!</b> We are glad to have you with us.</p>
			  <p>Your account on the <b>Carbynetech Timesheet Application</b> is now active. Sign in with your Carbynetech Microsoft account (<b>{H(e.Email)}</b>) – no separate password is needed.</p>
			  <p>Your details:</p>
			  <table style="border-collapse:collapse;font-size:14px">
			    {row("Employee code", e.EmployeeCode)}
			    {row("Department", department)}
			    {row("Reporting to", e.ManagerName)}
			  </table>
			  <p>With the application you can:</p>
			  <ul style="margin-top:0">
			    <li>Create your <b>user stories</b> and break them into <b>tasks</b></li>
			    <li>Log the hours you spend on each task, day by day</li>
			    <li>Submit your weekly timesheet for approval and track its status</li>
			  </ul>
			  {link}
			  <p>Please fill in your timesheet every week and submit it for approval. If you have any questions, please reach out to your reporting manager.</p>
			  <p>Regards,<br/>Carbynetech India Pvt Ltd</p>
			  <p style="font-size:12px;color:#6b7280">This is an automated email. Please do not reply to this email.</p>
			</div>
			""";

		var text = $"""
			Dear {e.FullName},

			Welcome to Carbynetech! We are glad to have you with us.

			Your account on the Carbynetech Timesheet Application is now active. Sign in with your Carbynetech Microsoft account ({e.Email}) - no separate password is needed.

			Your details:
			  Employee code: {e.EmployeeCode}
			  Department: {department}
			  Reporting to: {e.ManagerName}

			With the application you can:
			  - Create your user stories and break them into tasks
			  - Log the hours you spend on each task, day by day
			  - Submit your weekly timesheet for approval and track its status
			{(string.IsNullOrWhiteSpace(url) ? "" : $"\nOpen the Timesheet Application: {url}\n")}
			Please fill in your timesheet every week and submit it for approval. If you have any questions, please reach out to your reporting manager.

			Regards,
			Carbynetech India Pvt Ltd

			This is an automated email. Please do not reply to this email.
			""";
		return (html, text);
	}
}
