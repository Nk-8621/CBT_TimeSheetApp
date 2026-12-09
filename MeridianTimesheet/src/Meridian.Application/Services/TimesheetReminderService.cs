using System.Net;
using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Entities;

namespace Meridian.Application.Services;

/// <summary>
/// DAILY TIMESHEET REMINDER (Dec 2026). For the given day, emails every
/// active employee who:
///   * fills a timesheet (same rule as the My Timesheet menu - senior
///     leadership is exempt),
///   * has an email address,
///   * existed in the app on that day,
///   * had a working day (capacity &gt; 0 - not leave, holiday or week-off),
///   * and logged 0 hours on it,
///   * and was not already reminded for that day.
/// The daily schedule (every day except Monday, for the previous day) is in
/// Meridian.Api's TimesheetReminderHostedService.
/// </summary>
public class TimesheetReminderService(
	IEmployeeRepository employeeRepository,
	IAccessControlService accessControlService,
	IDayTypeResolutionService dayTypeResolutionService,
	ITimeEntryRepository timeEntryRepository,
	ITimesheetReminderRepository reminderRepository,
	IEmailSender emailSender,
	TimesheetReminderSettings settings) : ITimesheetReminderService
{
	public const string Subject = "Timesheet Application - Timesheet Status";

	public async Task<TimesheetReminderResultDto> RunAsync(DateOnly forDate, bool preview, CancellationToken ct = default)
	{
		var weekStart = forDate.AddDays(-(((int)forDate.DayOfWeek + 6) % 7)); // Monday
		var dayIndex = forDate.DayNumber - weekStart.DayNumber;                  // 0 = Monday

		var employees = (await employeeRepository.GetAllAsync(ct))
			.Where(e => e.IsActive
				&& !string.IsNullOrWhiteSpace(e.Email)
				&& DateOnly.FromDateTime(e.CreatedAt) <= forDate
				// NEVER NOTIFY: people listed in Common/NotifyExclusions.cs.
				&& !settings.IsExcluded(e.EmployeeCode)
				// TEST GROUP: when codes are listed, only those people get the email.
				&& Meridian.Application.Common.NotifyTestGroup.Allows(e.EmployeeCode))
			.ToList();

		var hoursByEmployee = (await timeEntryRepository.GetForEmployeesAsync(
				employees.Select(e => e.EmployeeId).ToList(), weekStart, weekStart, ct))
			.GroupBy(t => t.EmployeeId)
			.ToDictionary(g => g.Key, g => g.Sum(t => t.HoursByDay[dayIndex]));

		var alreadyReminded = await reminderRepository.GetRemindedEmployeeIdsAsync(forDate, ct);
		var results = new List<TimesheetReminderItemDto>();

		foreach (var employee in employees.OrderBy(e => e.FullName))
		{
			ct.ThrowIfCancellationRequested();

			if (hoursByEmployee.GetValueOrDefault(employee.EmployeeId) > 0) continue;

			var profile = await accessControlService.GetAccessProfileAsync(employee.EmployeeCode, ct);
			if (!profile.RequiresTimesheet) continue; // same rule as the My Timesheet menu

			var day = (await dayTypeResolutionService.ResolveWeekAsync(employee.EmployeeId, weekStart, ct))
				.FirstOrDefault(d => d.Date == forDate);
			if (day is null || day.CapacityHours <= 0) continue; // leave, holiday, week-off

			var email = employee.Email!.Trim();
			if (alreadyReminded.Contains(employee.EmployeeId))
			{
				results.Add(new(employee.EmployeeCode, employee.FullName, email, "AlreadySent"));
				continue;
			}
			if (preview)
			{
				results.Add(new(employee.EmployeeCode, employee.FullName, email, "WouldSend"));
				continue;
			}

			try
			{
				var (html, text) = BuildBody(employee, forDate);
				await emailSender.SendAsync(email, employee.FullName, Subject, html, text, ct);
				await reminderRepository.AddAsync(new TimesheetReminderLog
				{
					EmployeeId = employee.EmployeeId,
					ForDate = forDate,
					SentToEmail = email,
					SentAt = DateTime.UtcNow,
				}, ct);
				await reminderRepository.SaveChangesAsync(ct);
				results.Add(new(employee.EmployeeCode, employee.FullName, email, "Sent"));
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				results.Add(new(employee.EmployeeCode, employee.FullName, email, "Failed", ex.Message));
			}
		}

		return new TimesheetReminderResultDto(forDate, preview, employees.Count, results);
	}

	private (string Html, string Text) BuildBody(Employee employee, DateOnly forDate)
	{
		var day = forDate.ToString("dddd, dd MMM yyyy");
		var name = WebUtility.HtmlEncode(employee.FullName);
		var url = settings.AppUrl;
		var link = string.IsNullOrWhiteSpace(url)
			? ""
			: "<p><a href=\"" + WebUtility.HtmlEncode(url) + "\">Open the Timesheet Application</a></p>";

		// COLOURED EMAIL (Dec 2026) - kept for later. To use it: uncomment Common/EmailLayout.cs and
		// replace the "var html" below with these lines.
		// var html = Meridian.Application.Common.EmailLayout.Build(
		// 	"Daily timesheet reminder",
		// 	Meridian.Application.Common.EmailLayout.DailyReminder,
		// 	employee.FullName,
		// 	"Date",
		// 	day,
		// 	"No tasks / 0 hours added",
		// 	Meridian.Application.Common.EmailLayout.P("Your timesheet for this day has no tasks / 0 hours added. Please add tasks accordingly.")
		// 	+ Meridian.Application.Common.EmailLayout.P("If you were on leave that day, please set the day status to Leave in your timesheet."),
		// 	url);

		var html = $"""
			<div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2933;line-height:1.5">
			  <p>Dear {name},</p>
			  <p>Your timesheet for <b>{day}</b> has no tasks / 0 hours added.</p>
			  <p>Please add tasks accordingly.</p>
			  {link}
			  <p>If you were on leave that day, please set the day status to Leave in your timesheet.</p>
			  <p>Regards,<br/>Carbynetech India Pvt Ltd</p>
			  <p style="font-size:12px;color:#6b7280">This is an automated email. Please do not reply to this email.</p>
			</div>
			""";

		var text = $"""
			Dear {employee.FullName},

			Your timesheet for {day} has no tasks / 0 hours added.
			Please add tasks accordingly.
			{(string.IsNullOrWhiteSpace(url) ? "" : $"Open the Timesheet Application: {url}")}

			If you were on leave that day, please set the day status to Leave in your timesheet.

			Regards,
			Carbynetech India Pvt Ltd

			This is an automated email. Please do not reply to this email.
			""";
		return (html, text);
	}
}

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026): "TimesheetReminder" section of appsettings.json.</summary>
public class TimesheetReminderSettings
{
	/// <summary>Master switch for the daily job. Off by default.</summary>
	public bool Enabled { get; set; }

	/// <summary>Time of day (India time, HH:mm) the emails go out.</summary>
	public string SendTimeIst { get; set; } = "10:00";

	/// <summary>Days on which no email is sent (the check is for the day before).</summary>
	public string[] SkipDays { get; set; } = ["Monday"];

	/// <summary>Link shown in the email.</summary>
	public string AppUrl { get; set; } = "";

	// Employee lists are kept in code, not here (no employee codes in appsettings.json):
	//   test group  -> Meridian.Application/Common/NotifyTestGroup.cs
	//   never email -> Meridian.Application/Common/NotifyExclusions.cs

	/// <summary>NEVER NOTIFY (Dec 2026): true for anyone in Common/NotifyExclusions.cs.</summary>
	public bool IsExcluded(string employeeCode) => Meridian.Application.Common.NotifyExclusions.Contains(employeeCode);
}
