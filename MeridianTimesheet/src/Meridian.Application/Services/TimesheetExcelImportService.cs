using ClosedXML.Excel;
using Meridian.Application.Common;
using Meridian.Application.DTOs;
using Meridian.Application.Exceptions;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;

namespace Meridian.Application.Services;

public class TimesheetExcelImportService(
	ITimesheetService timesheetService,
	IEmployeeRepository employeeRepository,
	IUserStoryService userStoryService) : ITimesheetExcelImportService
{
	// Template / import layout: see GenerateTemplateAsync and ImportWeekAsync below.

	/// <summary>IMPORT (Dec 2026): reads the template below. For each row: the Project must be
	/// one of the employee's assigned projects; the billable type always comes from that
	/// allocation (column D is only for the employee's information). The User story is
	/// matched by name (ignoring case) among the employee's stories on that project - no
	/// duplicate story is created. A new name creates a new story for this week. A matched
	/// story whose dates don't cover the hours (or that was closed) is widened / reopened.
	/// RE-UPLOAD (Dec 2026): a task already in this week under the same story (same task
	/// name, ignoring case) gets its hours replaced with the file's hours; a new task is
	/// added, the same as adding one on screen. Nothing is ever deleted - lines that aren't
	/// in the file stay as they are. Updates run before new lines (lines losing hours
	/// first), so moving hours from one task to another isn't blocked by the day limit.
	/// The same task twice in one file: the second row is skipped.
	/// DAY CHECK (Dec 2026): a day that breaks a rule of the screen (holiday / W-OFF /
	/// leave, more than 8 h on the task, or more than the day has left) is left out whole -
	/// the row's other days are still saved, and the result lists the days left out.</summary>
	public async Task<ExcelImportResult> ImportWeekAsync(string employeeCode, DateOnly weekStartDate, Stream excelFileStream, CancellationToken ct = default)
	{
		var errors = new List<(int Row, string Message)>();
		var added = 0;
		var updated = 0;

		var employee = await employeeRepository.GetByCodeAsync(employeeCode, ct)
			?? throw new EntityNotFoundException("Employee", employeeCode);
		var allocations = (await employeeRepository.GetProjectAllocationsAsync(employee.EmployeeId, ct))
			.Where(a => a.Project is not null).ToList();
		// The same labels the template's Project list uses ("Name", or "Name (Code)" when two share a name).
		var sameName = allocations.GroupBy(a => a.Project!.Name, StringComparer.OrdinalIgnoreCase)
			.Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var projectByLabel = new Dictionary<string, Meridian.Domain.Entities.Project>(StringComparer.OrdinalIgnoreCase);
		foreach (var a in allocations)
		{
			projectByLabel.TryAdd(sameName.Contains(a.Project!.Name) ? $"{a.Project.Name} ({a.Project.Code})" : a.Project.Name, a.Project);
			projectByLabel.TryAdd($"{a.Project.Name} ({a.Project.Code})", a.Project);
		}
		var stories = (await userStoryService.GetForEmployeeAsync(employeeCode, ct)).ToList();
		// RE-UPLOAD (Dec 2026): the task lines already in this week, matched by story + task name.
		var week = await timesheetService.GetWeekAsync(employeeCode, weekStartDate, ct);
		var weekEntries = week.Entries;
		// DAY CHECK (Dec 2026): each day's type / capacity and the hours already logged on it.
		var dayTypes = week.DayTypes;
		var dayTotals = new decimal[7];
		foreach (var entry in weekEntries)
			for (var i = 0; i < 7; i++) dayTotals[i] += entry.HoursByDay[i];

		using var workbook = OpenWorkbook(excelFileStream);
		var worksheet = workbook.Worksheet(1);

		var headerRow = worksheet.RowsUsed()
			.FirstOrDefault(r => string.Equals(r.Cell(1).GetString().Trim(), "Project", StringComparison.OrdinalIgnoreCase)
				&& string.Equals(r.Cell(2).GetString().Trim(), "User story", StringComparison.OrdinalIgnoreCase));
		if (headerRow is null)
			return new ExcelImportResult(0, ["This isn't the current template - download the template again and fill that in (the header row must start with Project, User story)."]);

		// Read and check every row first; nothing is saved in this step.
		var updates = new List<(int Row, TimeEntryDto Entry, int StoryId, string TaskName, decimal[] Hours)>();
		var additions = new List<(int Row, Meridian.Domain.Entities.Project Project, string StoryName, string TaskName, decimal[] Hours)>();
		var firstRowOfTask = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (var row in worksheet.RowsUsed().Where(r => r.RowNumber() > headerRow.RowNumber()))
		{
			var rowNumber = row.RowNumber();
			var projectLabel = row.Cell(1).GetString().Trim();
			var storyName = row.Cell(2).GetString().Trim();
			var taskName = row.Cell(3).GetString().Trim();

			var (hoursByDay, hourError) = ReadWeekHours(row, rowNumber);
			// Completely empty row (the template's Billable type formula alone doesn't count) - skip quietly.
			if (projectLabel.Length == 0 && storyName.Length == 0 && taskName.Length == 0 && (hoursByDay?.Sum() ?? 0) == 0) continue;

			if (!projectByLabel.TryGetValue(projectLabel, out var project))
			{ errors.Add((rowNumber, $"Row {rowNumber}: project '{projectLabel}' is not one of your assigned projects - pick it from the list.")); continue; }
			if (storyName.Length == 0) { errors.Add((rowNumber, $"Row {rowNumber}: enter the User story name.")); continue; }
			if (taskName.Length == 0) { errors.Add((rowNumber, $"Row {rowNumber}: enter the Task name.")); continue; }
			if (hourError is not null) { errors.Add((rowNumber, hourError)); continue; }
			if (hoursByDay!.Sum() == 0) { errors.Add((rowNumber, $"Row {rowNumber}: enter hours for at least one day.")); continue; }

			// PROJECT DATES (Dec 2026): hours on a day outside the project's own start / end date -
			// the whole row is skipped. Checked here, before anything is saved, so no user story
			// is created or changed for it.
			var outsideDay = Enumerable.Range(0, 7)
				.Where(i => hoursByDay![i] > 0)
				.Select(i => (DateOnly?)weekStartDate.AddDays(i))
				.FirstOrDefault(d => (project.StartDate is DateOnly ps && d < ps) || (project.EndDate is DateOnly pe && d > pe));
			if (outsideDay is DateOnly day)
			{
				var limit = project.EndDate is DateOnly projectEnd && day > projectEnd
					? $"only till {projectEnd:dd MMM yyyy}"
					: $"only from {project.StartDate!.Value:dd MMM yyyy}";
				errors.Add((rowNumber, $"Row {rowNumber}: not imported - \"{project.Name}\" is assigned to you {limit} ({day:ddd d MMM} has hours). Please contact your admin."));
				continue;
			}

			var taskKey = $"{project.ProjectId}|{storyName}|{taskName}";
			if (firstRowOfTask.TryGetValue(taskKey, out var firstRow))
			{ errors.Add((rowNumber, $"Row {rowNumber}: '{taskName}' under '{storyName}' is already in this file (row {firstRow}) - not imported twice.")); continue; }
			firstRowOfTask[taskKey] = rowNumber;

			// Already in this week (same story, same task name)? Then its hours are updated.
			var story = FindStory(stories, project.ProjectId, storyName);
			var existing = story is null ? null : weekEntries
				.Where(e => e.UserStoryId == story.Id && string.Equals((e.Note ?? "").Trim(), taskName, StringComparison.OrdinalIgnoreCase))
				.OrderBy(e => e.Id)
				.FirstOrDefault();
			if (existing is not null) updates.Add((rowNumber, existing, story!.Id, taskName, hoursByDay));
			else additions.Add((rowNumber, project, storyName, taskName, hoursByDay));
		}

		// 1) Lines already in the week: hours replaced with the file's hours. Lines losing
		// hours go first, so the hours they free up can be used by the others.
		foreach (var u in updates.OrderBy(u => u.Hours.Sum() - u.Entry.HoursByDay.Sum()).ThenBy(u => u.Row))
		{
			try
			{
				var oldHours = u.Entry.HoursByDay;
				var (hours, leftOut, leftOutHours) = FitToDays(u.Hours, oldHours, dayTotals, dayTypes);
				if (hours.SequenceEqual(oldHours))
				{
					// Nothing to change: the same hours, or every changed day was left out.
					if (leftOut.Count == 0) updated++;
					else errors.Add((u.Row, $"Row {u.Row}: not updated - {string.Join("; ", leftOut)}."));
					continue;
				}

				var story = stories.First(st => st.Id == u.StoryId);
				if (hours.Any(h => h > 0))
					await EnsureStoryCoversAsync(employeeCode, story, hours, weekStartDate, stories, ct);
				// Same path as changing hours on screen - every rule applies.
				await timesheetService.UpdateEntryAsync(u.Entry.Id,
					new UpdateTimeEntryRequest(null, null, null, null, null, null, hours), ct);
				for (var i = 0; i < 7; i++) dayTotals[i] += hours[i] - oldHours[i];
				updated++;
				if (leftOut.Count > 0)
					errors.Add((u.Row, $"Row {u.Row}: updated without {string.Join("; ", leftOut)} - {leftOutHours:0.##} h not imported."));
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				errors.Add((u.Row, $"Row {u.Row}: {ex.Message}"));
			}
		}

		// 2) New task lines.
		var weekEnd = weekStartDate.AddDays(6);
		foreach (var a in additions.OrderBy(a => a.Row))
		{
			try
			{
				var (hours, leftOut, leftOutHours) = FitToDays(a.Hours, new decimal[7], dayTotals, dayTypes);
				if (hours.Sum() == 0)
				{
					errors.Add((a.Row, $"Row {a.Row}: not imported - {string.Join("; ", leftOut)}."));
					continue;
				}

				var story = FindStory(stories, a.Project.ProjectId, a.StoryName);
				if (story is null)
				{
					// New story for this week, kept inside the project's own dates.
					var start = a.Project.StartDate is DateOnly ps && ps > weekStartDate ? ps : weekStartDate;
					var end = a.Project.EndDate is DateOnly pe && pe < weekEnd ? pe : weekEnd;
					story = await userStoryService.CreateAsync(employeeCode, new CreateUserStoryRequest(a.StoryName, a.Project.ProjectId, start, end), ct);
					stories.Add(story);
				}
				else
				{
					story = await EnsureStoryCoversAsync(employeeCode, story, hours, weekStartDate, stories, ct);
				}

				// Same path as adding a task under a story on screen - every rule applies.
				await timesheetService.AddStoryTaskAsync(employeeCode, weekStartDate, new CreateStoryTaskRequest(story.Id, a.TaskName, hours), ct);
				for (var i = 0; i < 7; i++) dayTotals[i] += hours[i];
				added++;
				if (leftOut.Count > 0)
					errors.Add((a.Row, $"Row {a.Row}: imported without {string.Join("; ", leftOut)} - {leftOutHours:0.##} h not imported."));
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				errors.Add((a.Row, $"Row {a.Row}: {ex.Message}"));
			}
		}

		return new ExcelImportResult(added, errors.OrderBy(e => e.Row).Select(e => e.Message).ToList(), updated);
	}

	/// <summary>DAY CHECK (Dec 2026): the hours to save for one row. A day the file changes
	/// is left out whole (never cut down) when it breaks a rule of the screen: a holiday /
	/// W-OFF / leave day (0 h), more than 8 h on one task, or more than the day has left.
	/// Lowering a day's hours is always allowed. oldHours: the line's current hours (an
	/// update) or zeros (a new line); a left-out day of an update keeps its current hours.
	/// dayTotals: hours already logged on each day across all lines.</summary>
	private static (decimal[] Hours, List<string> LeftOut, decimal LeftOutHours) FitToDays(
		decimal[] fileHours, decimal[] oldHours, decimal[] dayTotals, IReadOnlyList<DayTypeDto> dayTypes)
	{
		var hours = (decimal[])oldHours.Clone();
		var leftOut = new List<string>();
		var leftOutHours = 0m;
		for (var i = 0; i < 7; i++)
		{
			var wanted = fileHours[i];
			if (wanted == oldHours[i]) continue;

			string? reason = null;
			if (wanted > oldHours[i] && i < dayTypes.Count)
			{
				var day = dayTypes[i];
				var capacity = day.CapacityHours;
				var otherLines = dayTotals[i] - oldHours[i];
				if (capacity == 0)
					reason = day.DayType switch { "H" => "holiday", "O" => "W-OFF", "L" => "leave", _ => "no hours allowed" };
				else if (wanted > TimeEntryRules.MaxHoursPerLinePerDay)
					reason = $"more than {TimeEntryRules.MaxHoursPerLinePerDay:0.##} h on one task";
				else if (otherLines + wanted > capacity)
				{
					var left = Math.Max(0m, capacity - otherLines);
					reason = left == 0
						? $"already full, {capacity:0.##} h"
						: $"only {left:0.##} h left, a day can hold at most {capacity:0.##} h";
				}
			}

			if (reason is null) { hours[i] = wanted; continue; }
			var label = i < dayTypes.Count ? dayTypes[i].Date.ToString("ddd d MMM") : $"Day {i + 1}";
			leftOut.Add($"{label} ({reason})");
			leftOutHours += wanted;
		}
		return (hours, leftOut, leftOutHours);
	}

	/// <summary>UNREADABLE FILE (Dec 2026): a damaged, password-protected or non-.xlsx file
	/// gets a clear message instead of "An unexpected error occurred".</summary>
	private static XLWorkbook OpenWorkbook(Stream excelFileStream)
	{
		try
		{
			return new XLWorkbook(excelFileStream);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			throw new BusinessRuleException("This file couldn't be read. Please download the template again, fill it in, and save it as an Excel (.xlsx) file without a password.");
		}
	}

	private static UserStoryDto? FindStory(List<UserStoryDto> stories, int projectId, string storyName) =>
		stories.FirstOrDefault(st => st.ProjectId == projectId && string.Equals(st.Name.Trim(), storyName, StringComparison.OrdinalIgnoreCase));

	/// <summary>A story whose dates don't cover the days that have hours (or that was
	/// closed) is widened / reopened, so the hours can be logged under it.</summary>
	private async Task<UserStoryDto> EnsureStoryCoversAsync(string employeeCode, UserStoryDto story, decimal[] hours, DateOnly weekStartDate, List<UserStoryDto> stories, CancellationToken ct)
	{
		var firstDay = weekStartDate.AddDays(Array.FindIndex(hours, h => h > 0));
		var lastDay = weekStartDate.AddDays(Array.FindLastIndex(hours, h => h > 0));
		if (story.IsActive && story.StartDate <= firstDay && story.EndDate >= lastDay) return story;

		var start = story.StartDate < firstDay ? story.StartDate : firstDay;
		var end = story.EndDate > lastDay ? story.EndDate : lastDay;
		var updatedStory = await userStoryService.UpdateAsync(employeeCode, story.Id, new UpdateUserStoryRequest(story.Name, start, end), ct);
		stories[stories.IndexOf(story)] = updatedStory;
		return updatedStory;
	}

	/// <summary>TEMPLATE (Dec 2026): the .xlsx an employee fills in and imports.
	/// A Project (list of the employee's own assigned projects) | B User story (free text)
	/// C Task (free text) | D Billable type (filled in from the project's allocation)
	/// E-K Mon..Sun hours. Client, Module, Billing Category and Notes are no longer asked for.
	/// The project list and each project's billable type sit on a hidden "Lists" sheet.</summary>
	public async Task<byte[]> GenerateTemplateAsync(string employeeCode, CancellationToken ct = default)
	{
		var employee = await employeeRepository.GetByCodeAsync(employeeCode, ct)
			?? throw new EntityNotFoundException("Employee", employeeCode);
		var allocations = (await employeeRepository.GetProjectAllocationsAsync(employee.EmployeeId, ct))
			.Where(a => a.Project is not null)
			.OrderBy(a => a.Project!.Name)
			.ToList();
		// Two assigned projects with the same name are told apart by their code.
		var sameName = allocations.GroupBy(a => a.Project!.Name, StringComparer.OrdinalIgnoreCase)
			.Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var projectRows = allocations
			.Select(a => (Label: sameName.Contains(a.Project!.Name) ? $"{a.Project.Name} ({a.Project.Code})" : a.Project!.Name,
				Type: BillableTypeLabel(a.Classification)))
			.ToList();

		using var workbook = new XLWorkbook();
		var sheet = workbook.Worksheets.Add("Timesheet Import");

		sheet.Cell(1, 1).Value = "Meridian Timesheet - Import Template";
		sheet.Cell(1, 1).Style.Font.Bold = true;
		sheet.Cell(1, 1).Style.Font.FontSize = 13;

		sheet.Cell(2, 1).Value = projectRows.Count == 0
			? "You are not assigned to any project yet - ask your manager to assign you before filling this in."
			: "Fill in one row per task line. Pick the Project from the list (only your assigned projects are shown) - Billable type fills in by itself. " +
			  "Type the User story and Task names. Hours are per day, Monday to Sunday - leave a day blank for 0 hours. Do not change the header row.";
		sheet.Range(2, 1, 2, 11).Merge();
		sheet.Cell(2, 1).Style.Font.Italic = true;
		sheet.Cell(2, 1).Style.Font.FontSize = 10;
		sheet.Row(2).Height = 30;
		sheet.Cell(2, 1).Style.Alignment.WrapText = true;

		string[] headers = ["Project", "User story", "Task", "Billable type", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
		var headerRow = sheet.Row(3);
		for (var i = 0; i < headers.Length; i++)
		{
			var cell = headerRow.Cell(i + 1);
			cell.Value = headers[i];
			cell.Style.Font.Bold = true;
			cell.Style.Fill.BackgroundColor = XLColor.FromArgb(0xE8, 0xEE, 0xF4);
			cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
		}

		// Hidden "Lists" sheet: the employee's projects and each one's billable type.
		var lists = workbook.Worksheets.Add("Lists");
		lists.Cell(1, 1).Value = "Project";
		lists.Cell(1, 2).Value = "Billable type";
		for (var r = 0; r < projectRows.Count; r++)
		{
			lists.Cell(r + 2, 1).Value = projectRows[r].Label;
			lists.Cell(r + 2, 2).Value = projectRows[r].Type;
		}
		lists.Visibility = XLWorksheetVisibility.Hidden;

		const int firstRow = 4, lastRow = 103;
		if (projectRows.Count > 0)
		{
			var lastListRow = projectRows.Count + 1;
			var projectValidation = sheet.Range(firstRow, 1, lastRow, 1).CreateDataValidation();
			projectValidation.List(lists.Range(2, 1, lastListRow, 1), true);
			projectValidation.IgnoreBlanks = true;

			var grey = XLColor.FromHtml("#F3F4F6");
			for (var r = firstRow; r <= lastRow; r++)
			{
				var typeCell = sheet.Cell(r, 4);
				typeCell.FormulaA1 = $"IFERROR(VLOOKUP(A{r},Lists!$A$2:$B${lastListRow},2,FALSE),\"\")";
				typeCell.Style.Fill.BackgroundColor = grey;
				typeCell.Style.Font.FontColor = XLColor.FromHtml("#4A5563");
			}
		}

		sheet.Column(1).Width = 36;
		sheet.Column(2).Width = 30;
		sheet.Column(3).Width = 34;
		sheet.Column(4).Width = 16;
		for (var c = 5; c <= 11; c++) sheet.Column(c).Width = 7;

		sheet.SheetView.FreezeRows(3);

		using var stream = new MemoryStream();
		workbook.SaveAs(stream);
		return stream.ToArray();
	}

	private static string BillableTypeLabel(string classification) => classification switch
	{
		"Billable" => "Billable",
		"PartialBillable" => "Partial billable",
		"NonBillable" => "Non-billable",
		_ => classification,
	};

	private static (decimal[]? HoursByDay, string? Error) ReadWeekHours(IXLRow row, int rowNumber)
	{
		var hoursByDay = new decimal[7];
		for (var i = 0; i < 7; i++)
		{
			var cellValue = row.Cell(5 + i).GetString().Trim();
			if (string.IsNullOrWhiteSpace(cellValue)) { hoursByDay[i] = 0; continue; }

			if (!decimal.TryParse(cellValue, out var hours) || hours < 0)
				return (null, $"Row {rowNumber}: '{cellValue}' isn't a valid number of hours.");

			hoursByDay[i] = hours;
		}
		return (hoursByDay, null);
	}
}