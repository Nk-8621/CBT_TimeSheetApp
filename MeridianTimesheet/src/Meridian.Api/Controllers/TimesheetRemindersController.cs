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
}
