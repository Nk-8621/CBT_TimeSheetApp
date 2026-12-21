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

	/// <summary>IMPORT (Dec 2026): reads the template above. For each row: the Project must be
	/// one of the employee's assigned projects; the billable type always comes from that
	/// allocation (column D is only for the employee's information). The User story is
	/// matched by name (ignoring case) among the employee's stories on that project - the
	/// task goes under it, and no duplicate is created. A new name creates a new story for
	/// this week. A matched story whose dates don't cover the hours is widened to cover them.
	/// Each row then becomes a task line under the story, the same as adding one on screen.</summary>
	public async Task<ExcelImportResult> ImportWeekAsync(string employeeCode, DateOnly weekStartDate, Stream excelFileStream, CancellationToken ct = default)
	{
		var errors = new List<string>();
		var imported = 0;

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

		using var workbook = new XLWorkbook(excelFileStream);
		var worksheet = workbook.Worksheet(1);

		var headerRow = worksheet.RowsUsed()
			.FirstOrDefault(r => string.Equals(r.Cell(1).GetString().Trim(), "Project", StringComparison.OrdinalIgnoreCase)
				&& string.Equals(r.Cell(2).GetString().Trim(), "User story", StringComparison.OrdinalIgnoreCase));
		if (headerRow is null)
			return new ExcelImportResult(0, ["This isn't the current template - download the template again and fill that in (the header row must start with Project, User story)."]);

		var weekEnd = weekStartDate.AddDays(6);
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
			{ errors.Add($"Row {rowNumber}: project '{projectLabel}' is not one of your assigned projects - pick it from the list."); continue; }
			if (storyName.Length == 0) { errors.Add($"Row {rowNumber}: enter the User story name."); continue; }
			if (taskName.Length == 0) { errors.Add($"Row {rowNumber}: enter the Task name."); continue; }
			if (hourError is not null) { errors.Add(hourError); continue; }
			if (hoursByDay!.Sum() == 0) { errors.Add($"Row {rowNumber}: enter hours for at least one day."); continue; }

			try
			{
				// Days that have hours - the story must cover them.
				var firstDay = weekStartDate.AddDays(Array.FindIndex(hoursByDay, h => h > 0));
				var lastDay = weekStartDate.AddDays(Array.FindLastIndex(hoursByDay, h => h > 0));

				var story = stories.FirstOrDefault(st => st.ProjectId == project.ProjectId && string.Equals(st.Name.Trim(), storyName, StringComparison.OrdinalIgnoreCase));
				if (story is null)
				{
					// New story for this week, kept inside the project's own dates.
					var start = project.StartDate is DateOnly ps && ps > weekStartDate ? ps : weekStartDate;
					var end = project.EndDate is DateOnly pe && pe < weekEnd ? pe : weekEnd;
					story = await userStoryService.CreateAsync(employeeCode, new CreateUserStoryRequest(storyName, project.ProjectId, start, end), ct);
					stories.Add(story);
				}
				else if (!story.IsActive || story.StartDate > firstDay || story.EndDate < lastDay)
				{
					// Existing story that doesn't cover these days (or was closed): widen it.
					var start = story.StartDate < firstDay ? story.StartDate : firstDay;
					var end = story.EndDate > lastDay ? story.EndDate : lastDay;
					var updated = await userStoryService.UpdateAsync(employeeCode, story.Id, new UpdateUserStoryRequest(story.Name, start, end), ct);
					stories[stories.IndexOf(story)] = updated;
					story = updated;
				}

				// Same path as adding a task under a story on screen - every rule applies.
				await timesheetService.AddStoryTaskAsync(employeeCode, weekStartDate, new CreateStoryTaskRequest(story.Id, taskName, hoursByDay), ct);
				imported++;
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				errors.Add($"Row {rowNumber}: {ex.Message}");
			}
		}

		return new ExcelImportResult(imported, errors);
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