using ClosedXML.Excel;

namespace Meridian.Application.Services;

/// <summary>
/// MY TIMESHEET DOWNLOAD (Dec 2026): builds one employee's week as an Excel file -
/// a title row, Employee / Reporting manager / Department / Status, then one row per task line:
/// Client | Project | Task name | Billable type | Mon .. Sun (hours per day).
/// </summary>
public static class TimesheetWeekExcelBuilder
{
	private static readonly XLColor HeaderFill = XLColor.FromArgb(0xE8, 0xEE, 0xF4);
	private static readonly XLColor LabelGrey = XLColor.FromHtml("#4A5563");

	// "General": whole hours show as 4, half hours as 4.5 (no trailing "4.").
	private const string HoursFormat = "General";

	/// <summary>One task line of the week. HoursByDay is Monday..Sunday.</summary>
	public record Line(string Client, string Project, string TaskName, string BillableType, decimal[] HoursByDay);

	public static byte[] Build(string employeeCode, string employeeName, string managerName, string departmentName,
		DateOnly weekStart, string statusLabel, IReadOnlyList<Line> lines)
	{
		using var workbook = new XLWorkbook();
		var sheet = workbook.Worksheets.Add("Timesheet");

		var weekEnd = weekStart.AddDays(6);
		sheet.Cell(1, 1).Value = $"Timesheet - {employeeCode} - week {weekStart:d MMM} – {weekEnd:d MMM yyyy}";
		sheet.Cell(1, 1).Style.Font.Bold = true;
		sheet.Cell(1, 1).Style.Font.FontSize = 13;

		// Label in column A, value in column B.
		var details = new (string Label, string Value)[]
		{
			("Employee", $"{employeeName} ({employeeCode})"),
			("Reporting manager", managerName),
			("Department", departmentName),
			("Status", statusLabel),
		};
		for (var i = 0; i < details.Length; i++)
		{
			var label = sheet.Cell(2 + i, 1);
			label.Value = details[i].Label;
			label.Style.Font.Bold = true;
			label.Style.Font.FontSize = 10;
			label.Style.Font.FontColor = LabelGrey;
			var value = sheet.Cell(2 + i, 2);
			value.Value = details[i].Value;
			value.Style.Font.FontSize = 10;
		}

		const int headerRow = 7;
		var headers = new List<string> { "Client", "Project", "Task name", "Billable type" };
		for (var i = 0; i < 7; i++)
			headers.Add(weekStart.AddDays(i).ToString("ddd dd-MMM"));

		for (var c = 0; c < headers.Count; c++)
		{
			var cell = sheet.Cell(headerRow, c + 1);
			cell.Value = headers[c];
			cell.Style.Font.Bold = true;
			cell.Style.Fill.BackgroundColor = HeaderFill;
			cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
			if (c >= 4) cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
		}

		var row = headerRow + 1;
		foreach (var line in lines)
		{
			sheet.Cell(row, 1).Value = line.Client;
			sheet.Cell(row, 2).Value = line.Project;
			sheet.Cell(row, 3).Value = line.TaskName;
			sheet.Cell(row, 4).Value = line.BillableType;
			for (var d = 0; d < 7; d++)
			{
				var cell = sheet.Cell(row, 5 + d);
				// A day with no hours stays blank, the same as the grid's "—".
				if (d < line.HoursByDay.Length && line.HoursByDay[d] != 0)
					cell.Value = (double)line.HoursByDay[d];
				cell.Style.NumberFormat.Format = HoursFormat;
				cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			}
			row++;
		}

		sheet.Column(1).Width = 24;
		sheet.Column(2).Width = 26;
		sheet.Column(3).Width = 36;
		sheet.Column(4).Width = 16;
		for (var c = 5; c <= 11; c++) sheet.Column(c).Width = 11;
		sheet.SheetView.FreezeRows(headerRow);

		using var stream = new MemoryStream();
		workbook.SaveAs(stream);
		return stream.ToArray();
	}

	/// <summary>Same wording as the screen (CLASSIFICATION_LABELS).</summary>
	public static string BillableTypeLabel(string classification) => classification switch
	{
		"Billable" => "Billable",
		"PartialBillable" => "Partial billable",
		"NonBillable" => "Non-billable",
		_ => classification,
	};

	/// <summary>Same wording as the screen (WEEK_STATUS_LABELS).</summary>
	public static string StatusLabel(string status) => status switch
	{
		"Draft" => "Draft",
		"PendingL1" => "Pending Level 1",
		"PendingL2" => "Pending Level 2",
		"Approved" => "Approved & Locked",
		"Rejected" => "Returned for Correction",
		_ => status,
	};
}
