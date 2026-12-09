using Meridian.Api.Background;
using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026): Admin-only, for testing.
/// POST api/timesheet-reminders/run?forDate=2026-12-01            -> preview (who would get it)
/// POST api/timesheet-reminders/run?forDate=2026-12-01&amp;send=true -> really sends</summary>
[ApiController]
[Route("api/timesheet-reminders")]
[Authorize]
public class TimesheetRemindersController(
	ITimesheetReminderService reminderService,
	INotStartedNotificationService notStartedNotificationService,
	ITimesheetStatusNotificationService statusNotificationService,
	IEmailSender emailSender,
	ICurrentUserService currentUser) : MeridianControllerBase(currentUser)
{
	[HttpPost("run")]
	public async Task<IActionResult> Run([FromQuery] DateOnly? forDate, [FromQuery] bool send = false, CancellationToken ct = default)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		if (send && !emailSender.IsConfigured)
			return BadRequest(new { message = "Email sending is not configured (Email section of appsettings.json)." });

		var date = forDate ?? DateOnly.FromDateTime(TimesheetReminderHostedService.IndiaNow()).AddDays(-1);
		return Ok(await reminderService.RunAsync(date, preview: !send, ct));
	}

	/// <summary>NOTIFY NOT STARTED (Dec 2026): the "Notify" button on Team Compliance.
	/// POST api/timesheet-reminders/not-started?weekStart=2026-11-30, body { "employeeCodes": [...] }</summary>
	[HttpPost("not-started")]
	public async Task<IActionResult> NotifyNotStarted([FromQuery] DateOnly weekStart, [FromBody] Meridian.Application.DTOs.NotStartedNotifyRequestDto request, CancellationToken ct = default)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		if (!emailSender.IsConfigured)
			return BadRequest(new { title = "Email is switched off. No emails were sent." });
		if (request.EmployeeCodes is null || request.EmployeeCodes.Count == 0)
			return BadRequest(new { title = "No employees to notify." });

		return Ok(await notStartedNotificationService.NotifyAsync(weekStart, request.EmployeeCodes, ct));
	}

	/// <summary>NOTIFY DRAFT (Dec 2026): the "Notify" button when the status filter is Draft.
	/// POST api/timesheet-reminders/draft?weekStart=2026-11-30, body { "employeeCodes": [...] }</summary>
	[HttpPost("draft")]
	public async Task<IActionResult> NotifyDraft([FromQuery] DateOnly weekStart, [FromBody] Meridian.Application.DTOs.NotStartedNotifyRequestDto request, CancellationToken ct = default)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		if (!emailSender.IsConfigured)
			return BadRequest(new { title = "Email is switched off. No emails were sent." });
		if (request.EmployeeCodes is null || request.EmployeeCodes.Count == 0)
			return BadRequest(new { title = "No employees to notify." });

		return Ok(await statusNotificationService.NotifyDraftAsync(weekStart, request.EmployeeCodes, ct));
	}

	/// <summary>NOTIFY LEVEL 1 APPROVERS (Dec 2026): who has timesheets Pending L1 in the week.
	/// GET api/timesheet-reminders/pending-level1?weekStart=2026-11-30</summary>
	[HttpGet("pending-level1")]
	public async Task<IActionResult> GetPendingLevel1([FromQuery] DateOnly weekStart, CancellationToken ct = default)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		return Ok(await statusNotificationService.GetPendingLevel1Async(weekStart, ct));
	}

	/// <summary>NOTIFY LEVEL 1 APPROVERS (Dec 2026): one email per ticked approver.
	/// POST api/timesheet-reminders/level1-approvers?weekStart=2026-11-30, body { "approverCodes": [...] }</summary>
	[HttpPost("level1-approvers")]
	public async Task<IActionResult> NotifyLevel1Approvers([FromQuery] DateOnly weekStart, [FromBody] Meridian.Application.DTOs.NotifyApproversRequestDto request, CancellationToken ct = default)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		if (!emailSender.IsConfigured)
			return BadRequest(new { title = "Email is switched off. No emails were sent." });
		if (request.ApproverCodes is null || request.ApproverCodes.Count == 0)
			return BadRequest(new { title = "No approvers to notify." });

		return Ok(await statusNotificationService.NotifyLevel1ApproversAsync(weekStart, request.ApproverCodes, ct));
	}
}
