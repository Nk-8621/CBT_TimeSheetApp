using Meridian.Application.Interfaces.Services;
using Meridian.Application.Services;

namespace Meridian.Api.Background;

/// <summary>
/// AUTO REMINDERS (Dec 2026), on when TimesheetReminder:Enabled is true:
///   * NotStartedDays (Tue-Sat) at each NotStartedTimesIst (11:00, 16:00): emails
///     everyone whose current week is Not Started (Application/Services/AutoReminderService).
///   * NotStartedDays at ApproverListTimeIst (11:00): each Level 1 approver gets the
///     list of their team's previous-week Not Started / Draft timesheets.
///   * DraftLastWeekDay/Time (Monday 10:00): Draft reminder for the previous week;
///     DraftThisWeekDay/Time (Friday 15:00): Draft reminder for the current week.
///   * The old daily "0 hours yesterday" email below only runs when
///     TimesheetReminder:ZeroHoursReminderEnabled is true (off by default).
/// If the site was down at a slot time, that slot goes out when it is back up the
/// same day (only the latest missed slot). A slot is never sent twice, even after
/// a restart (checked in Carbynetech_NotifyLog).
///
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
	private readonly HashSet<string> _doneSlots = []; // AUTO REMINDERS: "2026-12-15 11:00", "2026-12-15 approvers"

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		if (!settings.Enabled)
		{
			logger.LogInformation("Daily timesheet reminder is switched off (TimesheetReminder:Enabled).");
			return;
		}
		if (!TimeOnly.TryParse(settings.SendTimeIst, out var sendTime)) sendTime = new TimeOnly(10, 0);
		logger.LogInformation("Auto reminders on: Not Started at {Times} IST and approver lists at {ApproverTime} IST on {Days}. Old 0-hours email: {Old}.",
			string.Join(", ", settings.NotStartedTimesIst), settings.ApproverListTimeIst, string.Join(", ", settings.NotStartedDays),
			settings.ZeroHoursReminderEnabled ? $"on at {sendTime} IST" : "off");

		// Small delay so app start-up isn't slowed down.
		try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { return; }

		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				var now = IndiaNow();
				var today = DateOnly.FromDateTime(now);
				var skip = settings.SkipDays.Any(d => string.Equals(d, now.DayOfWeek.ToString(), StringComparison.OrdinalIgnoreCase));

				// AUTO REMINDERS (Dec 2026)
				await RunAutoRemindersAsync(now, today, stoppingToken);

				if (settings.ZeroHoursReminderEnabled && !skip && TimeOnly.FromDateTime(now) >= sendTime && _doneForDate != today)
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

	/// <summary>AUTO REMINDERS (Dec 2026): sends the latest Not Started slot and the
	/// approver lists for today, once each.</summary>
	private async Task RunAutoRemindersAsync(DateTime now, DateOnly today, CancellationToken ct)
	{
		await RunDraftRemindersAsync(now, today, ct);
		if (!settings.NotStartedDays.Any(d => string.Equals(d, now.DayOfWeek.ToString(), StringComparison.OrdinalIgnoreCase))) return;

		var time = TimeOnly.FromDateTime(now);
		var offset = now - DateTime.UtcNow; // India time - UTC
		DateTime SlotUtc(TimeOnly t) => today.ToDateTime(t) - offset;

		// Latest employee slot that has started today (a missed earlier slot is not sent as well).
		TimeOnly? slot = settings.NotStartedTimesIst
			.Select(s => TimeOnly.TryParse(s, out var t) ? t : (TimeOnly?)null)
			.Where(t => t is not null && t <= time)
			.Max();
		var slotKey = slot is null ? null : today.ToString("yyyy-MM-dd") + " " + slot.Value.ToString("HH:mm");

		var approverTime = TimeOnly.TryParse(settings.ApproverListTimeIst, out var at) ? at : new TimeOnly(11, 0);
		var approverKey = $"{today:yyyy-MM-dd} approvers";
		var approversDue = time >= approverTime && !_doneSlots.Contains(approverKey);
		var employeesDue = slotKey is not null && !_doneSlots.Contains(slotKey);
		if (!approversDue && !employeesDue) return;

		using var scope = scopeFactory.CreateScope();
		var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();
		if (!email.IsConfigured)
		{
			logger.LogWarning("Auto reminders: email is not configured (Email section) - nothing sent.");
			if (employeesDue) _doneSlots.Add(slotKey!);
			if (approversDue) _doneSlots.Add(approverKey);
			return;
		}
		var service = scope.ServiceProvider.GetRequiredService<IAutoReminderService>();

		if (employeesDue)
		{
			var sent = await service.RemindNotStartedAsync(today, SlotUtc(slot!.Value), ct);
			logger.LogInformation("Not Started reminder {Slot}: {Result}.", slotKey, sent is null ? "already sent" : $"{sent} emailed");
			_doneSlots.Add(slotKey!);
		}
		if (approversDue)
		{
			var sent = await service.SendApproverListsAsync(today, SlotUtc(approverTime), ct);
			logger.LogInformation("Approver lists {Date}: {Result}.", today, sent is null ? "already sent" : $"{sent} approvers emailed");
			_doneSlots.Add(approverKey);
		}
	}

	/// <summary>DRAFT REMINDERS (Dec 2026): Monday 10:00 for last week, Friday 15:00
	/// for this week (TimesheetReminder:DraftLastWeek*/DraftThisWeek*), once each.</summary>
	private async Task RunDraftRemindersAsync(DateTime now, DateOnly today, CancellationToken ct)
	{
		var time = TimeOnly.FromDateTime(now);
		var offset = now - DateTime.UtcNow;
		var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

		foreach (var (day, at, weekStart, label) in new[]
		{
			(settings.DraftLastWeekDay, settings.DraftLastWeekTimeIst, monday.AddDays(-7), "last week"),
			(settings.DraftThisWeekDay, settings.DraftThisWeekTimeIst, monday, "this week"),
		})
		{
			if (!string.Equals(day, now.DayOfWeek.ToString(), StringComparison.OrdinalIgnoreCase)) continue;
			var slot = TimeOnly.TryParse(at, out var t) ? t : (TimeOnly?)null;
			if (slot is null || time < slot) continue;
			var key = today.ToString("yyyy-MM-dd") + " draft " + label;
			if (_doneSlots.Contains(key)) continue;

			using var scope = scopeFactory.CreateScope();
			if (!scope.ServiceProvider.GetRequiredService<IEmailSender>().IsConfigured)
			{
				logger.LogWarning("Draft reminder: email is not configured (Email section) - nothing sent.");
				_doneSlots.Add(key);
				continue;
			}
			var sent = await scope.ServiceProvider.GetRequiredService<IAutoReminderService>()
				.RemindDraftAsync(weekStart, today.ToDateTime(slot.Value) - offset, ct);
			logger.LogInformation("Draft reminder ({Label}) {Date}: {Result}.", label, today, sent is null ? "already sent" : $"{sent} emailed");
			_doneSlots.Add(key);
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
