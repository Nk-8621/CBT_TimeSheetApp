using Meridian.Application.Interfaces.Services;
using Meridian.Application.Services;

namespace Meridian.Api.Background;

/// <summary>
/// DAILY TIMESHEET REMINDER (Dec 2026). Every day except the days in
/// TimesheetReminder:SkipDays (Monday), at TimesheetReminder:SendTimeIst
/// (India time), emails everyone who logged 0 hours on the previous working
/// day. Checks every few minutes, so if the site was asleep at 10:00 the
/// emails still go out once it wakes up the same day. Nobody gets the email
/// twice for the same day (Carbynetech_TimesheetReminderLog).
///
/// IIS: set the app pool to Start mode = AlwaysRunning and Idle time-out = 0
/// (and the site to Preload enabled), otherwise IIS stops the app when no one
/// is using it and the reminder only goes out after the first visit.
/// </summary>
public class TimesheetReminderHostedService(
	IServiceScopeFactory scopeFactory,
	TimesheetReminderSettings settings,
	ILogger<TimesheetReminderHostedService> logger) : BackgroundService
{
	private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(5);
	private DateOnly? _doneForDate;

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		if (!settings.Enabled)
		{
			logger.LogInformation("Daily timesheet reminder is switched off (TimesheetReminder:Enabled).");
			return;
		}
		if (!TimeOnly.TryParse(settings.SendTimeIst, out var sendTime)) sendTime = new TimeOnly(10, 0);
		logger.LogInformation("Daily timesheet reminder on: {Time} IST, skipped on {Days}.", sendTime, string.Join(", ", settings.SkipDays));

		// Small delay so app start-up isn't slowed down.
		try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { return; }

		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				var now = IndiaNow();
				var today = DateOnly.FromDateTime(now);
				var skip = settings.SkipDays.Any(d => string.Equals(d, now.DayOfWeek.ToString(), StringComparison.OrdinalIgnoreCase));

				if (!skip && TimeOnly.FromDateTime(now) >= sendTime && _doneForDate != today)
				{
					var forDate = today.AddDays(-1);
					using var scope = scopeFactory.CreateScope();
					var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();
					if (!email.IsConfigured)
					{
						logger.LogWarning("Daily timesheet reminder: email is not configured (Email section) - nothing sent.");
					}
					else
					{
						var service = scope.ServiceProvider.GetRequiredService<ITimesheetReminderService>();
						var result = await service.RunAsync(forDate, preview: false, stoppingToken);
						var sent = result.Reminders.Count(r => r.Status == "Sent");
						var failed = result.Reminders.Where(r => r.Status == "Failed").ToList();
						logger.LogInformation("Daily timesheet reminder for {Date}: {Sent} sent, {Failed} failed.", forDate, sent, failed.Count);
						foreach (var f in failed)
							logger.LogWarning("Reminder to {Code} ({Email}) failed: {Error}", f.EmployeeCode, f.Email, f.Error);
					}
					_doneForDate = today;
				}
			}
			catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
			catch (Exception ex)
			{
				// Try again at the next check.
				logger.LogError(ex, "Daily timesheet reminder failed.");
			}

			try { await Task.Delay(CheckEvery, stoppingToken); } catch (OperationCanceledException) { break; }
		}
	}

	internal static DateTime IndiaNow()
	{
		foreach (var id in new[] { "India Standard Time", "Asia/Kolkata" })
		{
			try { return TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, id); }
			catch (TimeZoneNotFoundException) { }
			catch (InvalidTimeZoneException) { }
		}
		return DateTime.UtcNow.AddHours(5.5);
	}
}
