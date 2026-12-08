using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Entities;

namespace Meridian.Application.Services;

/// <summary>
/// EFFECTIVE HOURS (Dec 2026): Master Data > Effective Hours. HR's Keka
/// Excel (one row per employee per day: Employee Code, Employee Name, Date,
/// Effective Hours) is uploaded by an admin; the screen shows each active
/// employee's timesheet hours next to their effective hours for any dates.
/// </summary>
public class EffectiveHoursService(
	IEmployeeRepository employeeRepository,
	IMasterDataRepository masterDataRepository,
	ITimeEntryRepository timeEntryRepository,
	IEffectiveHoursRepository effectiveHoursRepository,
	IDayTypeResolutionService dayTypeResolutionService) : IEffectiveHoursService
{
	private const int MaxErrorsShown = 50;

	public async Task<EffectiveHoursReportDto> GetAsync(DateOnly from, DateOnly to, int? departmentId, CancellationToken ct = default)
	{
		var deptById = (await masterDataRepository.GetDepartmentsAsync(ct)).ToDictionary(x => x.DepartmentId);
		var employees = (await employeeRepository.GetAllAsync(ct))
			// CLIENT LOCATION (Dec 2026): people at a client location are left out.
			.Where(e => e.IsActive && !e.IsAtClientLocation && (departmentId is not int dept || e.DepartmentId == dept))
			.ToList();

		// Timesheet hours per employee per day: every logged line (any status),
		// only the days inside from..to.
		var weekFrom = MondayOf(from);
		var weekTo = MondayOf(to);
		var entries = await timeEntryRepository.GetForEmployeesAsync(employees.Select(e => e.EmployeeId).ToList(), weekFrom, weekTo, ct);
		var timesheetHours = new Dictionary<(int EmployeeId, DateOnly Date), decimal>();
		foreach (var entry in entries)
		{
			for (var i = 0; i < entry.HoursByDay.Length && i < 7; i++)
			{
				var day = entry.WeekStartDate.AddDays(i);
				if (day < from || day > to || entry.HoursByDay[i] == 0) continue;
				var key = (entry.EmployeeId, day);
				timesheetHours[key] = timesheetHours.GetValueOrDefault(key) + entry.HoursByDay[i];
			}
		}

		var effective = (await effectiveHoursRepository.GetForRangeAsync(from, to, ct))
			.ToDictionary(h => (h.EmployeeId, h.WorkDate), h => h.Hours);

		var dates = new List<DateOnly>();
		for (var d = from; d <= to; d = d.AddDays(1)) dates.Add(d);

		// LEAVE DAYS (Dec 2026): each day's type (leave, holiday, week-off ...),
		// the same way Team Compliance works it out, so leave shows with 0 hours.
		var dayTypes = new Dictionary<(int EmployeeId, DateOnly Date), string>();
		foreach (var e in employees)
			for (var w = weekFrom; w <= weekTo; w = w.AddDays(7))
				foreach (var dt in await dayTypeResolutionService.ResolveWeekAsync(e.EmployeeId, w, ct))
					dayTypes[(e.EmployeeId, dt.Date)] = dt.DayType;

		var rows = employees
			.Select(e => new EffectiveHoursRowDto(
				e.EmployeeCode,
				e.FullName,
				e.Designation,
				deptById.TryGetValue(e.DepartmentId, out var dept) ? dept.Name : "—",
				dates.Select(d => new EffectiveHoursDayDto(
					d,
					effective.TryGetValue((e.EmployeeId, d), out var h) ? h : null,
					timesheetHours.GetValueOrDefault((e.EmployeeId, d)),
					dayTypes.GetValueOrDefault((e.EmployeeId, d), "W"))).ToList()))
			.OrderBy(r => r.FullName)
			.ToList();

		var uploads = (await effectiveHoursRepository.GetUploadsOverlappingAsync(from, to, ct))
			.Select(u => new EffectiveHoursUploadInfoDto(u.FileName, u.FromDate, u.ToDate, u.RowCount, u.UploadedBy?.FullName ?? "", u.UploadedAt))
			.ToList();

		return new EffectiveHoursReportDto(from, to, uploads, rows);
	}

	public async Task<EffectiveHoursImportResultDto> ImportAsync(Stream excelFile, string fileName, string uploadedByEmployeeCode, DateOnly weekStart, CancellationToken ct = default)
	{
		var errors = new List<string>();
		var uploader = await employeeRepository.GetByCodeAsync(uploadedByEmployeeCode, ct);
		if (uploader is null) return new EffectiveHoursImportResultDto(0, null, null, ["Your employee record was not found."]);

		var employeesByCode = (await employeeRepository.GetAllAsync(ct))
			.ToDictionary(e => e.EmployeeCode.Trim(), StringComparer.OrdinalIgnoreCase);

		using var workbook = new XLWorkbook(excelFile);
		var sheet = workbook.Worksheets.FirstOrDefault(w => string.Equals(w.Name.Trim(), "Effective Hours", StringComparison.OrdinalIgnoreCase))
			?? workbook.Worksheet(1);

		// Header row: the first row that has "Employee Code" in it.
		var headerRow = sheet.RowsUsed().FirstOrDefault(r => r.CellsUsed().Any(c => Norm(c.GetString()) == "employeecode"));
		if (headerRow is null)
			return new EffectiveHoursImportResultDto(0, null, null, ["Couldn't find the header row - it needs the columns Employee Code, Date and Effective Hours (see the template)."]);

		int codeCol = 0, dateCol = 0, hoursCol = 0;
		foreach (var cell in headerRow.CellsUsed())
		{
			var h = Norm(cell.GetString());
			var col = cell.Address.ColumnNumber;
			if (h == "employeecode") codeCol = col;
			else if (h == "date" || h == "attendancedate") dateCol = col;
			else if (h.StartsWith("effectivehours")) hoursCol = col;
		}
		if (codeCol == 0 || dateCol == 0 || hoursCol == 0)
			return new EffectiveHoursImportResultDto(0, null, null, ["The header row needs the columns Employee Code, Date and Effective Hours (see the template)."]);

		// WEEKLY UPLOAD: one file per week - rows for other dates are skipped.
		weekStart = MondayOf(weekStart);
		var weekEnd = weekStart.AddDays(6);

		// Same employee and day twice in the file: the last row wins.
		var byKey = new Dictionary<(int EmployeeId, DateOnly Date), decimal>();
		foreach (var row in sheet.RowsUsed().Where(r => r.RowNumber() > headerRow.RowNumber()))
		{
			var n = row.RowNumber();
			var code = row.Cell(codeCol).GetString().Trim();
			var dateCell = row.Cell(dateCol);
			var hoursCell = row.Cell(hoursCol);
			if (code.Length == 0 && dateCell.IsEmpty() && hoursCell.IsEmpty()) continue; // blank row

			if (!employeesByCode.TryGetValue(code, out var employee)) { AddError(errors, $"Row {n}: employee code '{code}' not found."); continue; }
			if (!TryReadDate(dateCell, out var date)) { AddError(errors, $"Row {n}: date '{dateCell.GetString()}' is not a valid date."); continue; }
			if (!TryReadHours(hoursCell, out var hours)) { AddError(errors, $"Row {n}: effective hours '{hoursCell.GetString()}' is not valid (use a number, e.g. 8.5)."); continue; }
			if (hours < 0 || hours > 24) { AddError(errors, $"Row {n}: effective hours must be between 0 and 24."); continue; }
			if (date < weekStart || date > weekEnd) { AddError(errors, $"Row {n}: {date:dd MMM yyyy} is outside the week {weekStart:dd MMM} – {weekEnd:dd MMM yyyy}."); continue; }

			byKey[(employee.EmployeeId, date)] = Math.Round(hours, 2);
		}

		if (byKey.Count == 0)
			return new EffectiveHoursImportResultDto(0, null, null, errors.Count > 0 ? errors : ["The file has no data rows."]);

		var fromDate = byKey.Keys.Min(k => k.Date);
		var toDate = byKey.Keys.Max(k => k.Date);
		var upload = new EffectiveHoursUpload
		{
			FileName = Path.GetFileName(fileName).Length > 260 ? Path.GetFileName(fileName)[..260] : Path.GetFileName(fileName),
			FromDate = fromDate,
			ToDate = toDate,
			RowCount = byKey.Count,
			UploadedByEmployeeId = uploader.EmployeeId,
			UploadedAt = DateTime.UtcNow,
		};
		var rows = byKey.Select(kv => new EmployeeEffectiveHours { EmployeeId = kv.Key.EmployeeId, WorkDate = kv.Key.Date, Hours = kv.Value }).ToList();
		await effectiveHoursRepository.SaveUploadAsync(upload, rows, ct);

		return new EffectiveHoursImportResultDto(rows.Count, fromDate, toDate, errors);
	}

	public async Task<IReadOnlyList<EffectiveHoursUploadInfoDto>> GetRecentUploadsAsync(int take, CancellationToken ct = default) =>
		(await effectiveHoursRepository.GetRecentUploadsAsync(take, ct))
			.Select(u => new EffectiveHoursUploadInfoDto(u.FileName, u.FromDate, u.ToDate, u.RowCount, u.UploadedBy?.FullName ?? "", u.UploadedAt))
			.ToList();

	public byte[] BuildTemplate()
	{
		using var workbook = new XLWorkbook();
		var sheet = workbook.Worksheets.Add("Effective Hours");
		string[] headers = ["Employee Code", "Employee Name", "Date", "Effective Hours"];
		double[] widths = [16, 28, 16, 18];
		for (var c = 1; c <= headers.Length; c++)
		{
			var cell = sheet.Cell(1, c);
			cell.Value = headers[c - 1];
			cell.Style.Font.Bold = true;
			cell.Style.Font.FontColor = XLColor.White;
			cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E79");
			sheet.Column(c).Width = widths[c - 1];
		}
		// Example rows (blue) - HR replaces them.
		// Effective Hours as h:mm, exactly as Keka shows it (8h 17m -> 8:17).
		object[][] examples =
		[
			["CBT0001", "Employee 1", new DateTime(2026, 11, 30), new TimeSpan(8, 17, 0)],
			["CBT0001", "Employee 1", new DateTime(2026, 12, 1), new TimeSpan(7, 45, 0)],
			["CBT0002", "Employee 2", new DateTime(2026, 11, 30), new TimeSpan(9, 0, 0)],
		];
		for (var r = 0; r < examples.Length; r++)
		{
			sheet.Cell(r + 2, 1).Value = (string)examples[r][0];
			sheet.Cell(r + 2, 2).Value = (string)examples[r][1];
			sheet.Cell(r + 2, 3).Value = (DateTime)examples[r][2];
			sheet.Cell(r + 2, 4).Value = (TimeSpan)examples[r][3];
			for (var c = 1; c <= 4; c++) sheet.Cell(r + 2, c).Style.Font.FontColor = XLColor.FromHtml("#0000FF");
		}
		for (var r = 2; r <= 1000; r++)
		{
			sheet.Cell(r, 3).Style.DateFormat.Format = "dd-MMM-yyyy";
			sheet.Cell(r, 4).Style.NumberFormat.Format = "[h]:mm";
		}
		sheet.SheetView.FreezeRows(1);

		var help = workbook.Worksheets.Add("Instructions");
		string[] lines =
		[
			"How to fill this file (one file per week)",
			"",
			"1. One row per employee per day of ONE week (Monday to Sunday), on the \"Effective Hours\" sheet. Keep the header row.",
			"2. Employee Code: the Carbynetech code, e.g. CBT1268. Rows are matched to employees by this code.",
			"3. Employee Name: for reference only.",
			"4. Date: the attendance date, e.g. 30-Nov-2026.",
			"5. Effective Hours: Keka effective hours for that day as hours:minutes, e.g. 8h 17m = 8:17, 7h 45m = 7:45, 9h = 9:00. (A decimal like 8.5 is also accepted.)",
			"6. Leave out days with no effective hours (leave, holiday, week-off), or enter 0.",
			"7. Rows 2-4 are examples (blue text). Replace them with real data.",
			"",
			"Upload it in Insights > Effective Hours with that week selected. Uploading again for the same week replaces the earlier hours.",
		];
		for (var i = 0; i < lines.Length; i++) help.Cell(i + 1, 1).Value = lines[i];
		help.Cell(1, 1).Style.Font.Bold = true;
		help.Column(1).Width = 110;

		using var stream = new MemoryStream();
		workbook.SaveAs(stream);
		return stream.ToArray();
	}

	private static void AddError(List<string> errors, string message)
	{
		if (errors.Count < MaxErrorsShown) errors.Add(message);
		else if (errors.Count == MaxErrorsShown) errors.Add("More rows have problems - only the first 50 are listed.");
	}

	private static DateOnly MondayOf(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

	private static string Norm(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

	private static readonly string[] DateFormats =
		["dd-MMM-yyyy", "d-MMM-yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd MMM yyyy", "d MMM yyyy", "dd.MM.yyyy"];

	private static bool TryReadDate(IXLCell cell, out DateOnly date)
	{
		date = default;
		if (cell.DataType == XLDataType.DateTime) { date = DateOnly.FromDateTime(cell.GetDateTime()); return true; }
		if (cell.DataType == XLDataType.Number)
		{
			var serial = cell.GetDouble(); // Excel date serial
			if (serial < 1 || serial > 2958465) return false;
			date = DateOnly.FromDateTime(DateTime.FromOADate(serial));
			return true;
		}
		var text = cell.GetString().Trim();
		if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)) { date = DateOnly.FromDateTime(dt); return true; }
		return false;
	}

	// "8.5", "8:30", "08:30:00", "8h 30m", "8 hrs 30 mins", or an Excel time / number cell.
	private static bool TryReadHours(IXLCell cell, out decimal hours)
	{
		hours = 0;
		if (cell.DataType == XLDataType.TimeSpan) { hours = (decimal)cell.GetTimeSpan().TotalHours; return true; }
		if (cell.DataType == XLDataType.DateTime) { hours = (decimal)cell.GetDateTime().TimeOfDay.TotalHours; return true; }
		if (cell.DataType == XLDataType.Number)
		{
			var value = cell.GetDouble();
			// A time typed into an h:mm cell (8:17) is stored by Excel as a fraction of a day.
			var format = cell.Style.NumberFormat.Format ?? "";
			hours = format.Contains(':') ? (decimal)(value * 24) : (decimal)value;
			return true;
		}

		var text = cell.GetString().Trim().ToLowerInvariant();
		if (text.Length == 0) return false;
		if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out hours)) return true;

		var colon = ColonPattern.Match(text);
		if (colon.Success) { hours = int.Parse(colon.Groups[1].Value) + int.Parse(colon.Groups[2].Value) / 60m; return true; }

		var hm = HoursMinutesPattern.Match(text);
		if (hm.Success && (hm.Groups[1].Success || hm.Groups[2].Success))
		{
			var h = hm.Groups[1].Success ? decimal.Parse(hm.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
			var m = hm.Groups[2].Success ? decimal.Parse(hm.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
			hours = h + m / 60m;
			return true;
		}
		return false;
	}

	private static readonly Regex ColonPattern = new(@"^(\d{1,2}):(\d{2})(?::\d{2})?$", RegexOptions.Compiled);
	private static readonly Regex HoursMinutesPattern = new(@"^(?:(\d+(?:\.\d+)?)\s*h(?:rs?|ours?)?)?\s*(?:(\d+)\s*m(?:ins?|inutes?)?)?$", RegexOptions.Compiled);
}
