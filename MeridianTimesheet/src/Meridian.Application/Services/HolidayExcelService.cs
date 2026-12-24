using System.Globalization;
using ClosedXML.Excel;
using Meridian.Application.DTOs;
using Meridian.Application.Exceptions;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Entities;
using Meridian.Domain.Enums;

namespace Meridian.Application.Services;

/// <summary>
/// HOLIDAY UPLOAD (Dec 2026): Master Data -> Holiday Calendar (Admin only).
/// Template columns: Date | Holiday name | Applies to | Client.
/// - Date and Holiday name are required.
/// - Applies to (location) can be blank - it is then "All India", the same
///   default as the Add holiday form.
/// - Client can be blank or "Carbynetech" (a Carbynetech holiday - company-wide,
///   saved with no client, like "All clients" on the Add holiday form), or one of
///   the clients (Customer accounts) in Master Data - the template's drop-down lists them.
/// The same Date + Applies to + Client must not repeat, in the file or in the
/// app (the database's unique index). If any row has a problem, nothing is saved.
/// </summary>
public class HolidayExcelService(IMasterDataRepository repository) : IHolidayExcelService
{
	private const string DefaultLocation = "All India"; // same default as the Add holiday form
	private const string CompanyName = "Carbynetech";   // first in the drop-down = a company-wide holiday
	private const int NameMaxLength = 150;              // Carbynetech_Holiday.Name
	private const int LocationMaxLength = 100;          // Carbynetech_Holiday.Location
	private const int LastTemplateRow = 1000;
	private static readonly string[] DateFormats =
		["dd-MM-yyyy", "d-M-yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MMM-yyyy", "d-MMM-yyyy", "dd MMM yyyy", "d MMM yyyy"];

	public async Task<byte[]> GenerateTemplateAsync(CancellationToken ct = default)
	{
		var clientNames = await ClientNamesAsync(ct);

		using var workbook = new XLWorkbook();
		var sheet = workbook.Worksheets.Add("Holidays");
		var headers = new[] { "Date (DD-MM-YYYY)", "Holiday Name", "Applies To", "Client Name" };
		for (var col = 1; col <= headers.Length; col++)
		{
			var cell = sheet.Cell(1, col);
			cell.Value = headers[col - 1];
			cell.Style.Font.Bold = true;
			cell.Style.Font.FontColor = XLColor.White;
			cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#173A5E");
		}
		sheet.Column(1).Width = 20;
		sheet.Column(2).Width = 35;
		sheet.Column(3).Width = 22;
		sheet.Column(4).Width = 35;
		sheet.Range(2, 1, LastTemplateRow, 1).Style.DateFormat.Format = "dd-mm-yyyy";
		sheet.SheetView.FreezeRows(1);

		var help = workbook.Worksheets.Add("How to fill");
		var lines = new[]
		{
			"One row per holiday.",
			"Date - the holiday date (DD-MM-YYYY). Required.",
			$"Holiday Name - e.g. Republic Day (up to {NameMaxLength} characters). Required.",
			$"Applies To - the location, e.g. All India or Hyderabad. Leave empty for \"{DefaultLocation}\".",
			$"Client Name - pick {CompanyName} (or leave it empty) for a Carbynetech holiday, or pick a client from the drop-down for that client's holiday.",
			"The same Date + Applies To + Client Name can appear only once - in the file and in the app.",
			"If any row has a problem, nothing is saved - fix the rows listed and upload again.",
		};
		help.Cell(1, 1).Value = "How to fill the Holidays sheet";
		help.Cell(1, 1).Style.Font.Bold = true;
		for (var i = 0; i < lines.Length; i++)
			help.Cell(i + 3, 1).Value = lines[i];
		help.Column(1).Width = 100;

		// Hidden sheet that holds the client drop-down list.
		var lists = workbook.Worksheets.Add("Lists");
		for (var i = 0; i < clientNames.Count; i++)
			lists.Cell(i + 1, 1).Value = clientNames[i];
		lists.Hide();

		if (clientNames.Count > 0)
		{
			var validation = sheet.Range(2, 4, LastTemplateRow, 4).CreateDataValidation();
			validation.List(lists.Range(1, 1, clientNames.Count, 1), true);
			validation.IgnoreBlanks = true;
			validation.ErrorTitle = "Not in the list";
			validation.ErrorMessage = $"Pick {CompanyName} or a client from the list.";
		}

		using var stream = new MemoryStream();
		workbook.SaveAs(stream);
		return stream.ToArray();
	}

	public async Task<HolidayImportResultDto> ImportAsync(Stream file, CancellationToken ct = default)
	{
		var errors = new List<string>();
		var validRows = new List<(DateOnly Date, string Name, string Location, int? AccountId, int RowNumber)>();

		// Only clients (Customer accounts) can be picked - the same list as the template.
		var clientsByName = (await repository.GetAccountsAsync(ct))
			.Where(a => a.AccountType == AccountType.Customer && !string.IsNullOrWhiteSpace(a.Name))
			.GroupBy(a => a.Name.Trim(), StringComparer.OrdinalIgnoreCase)
			.ToDictionary(g => g.Key, g => g.First().AccountId, StringComparer.OrdinalIgnoreCase);
		var existing = await repository.GetHolidaysAsync(ct: ct);
		// A Carbynetech holiday already saved under an Internal account (e.g. the "Carbynetech"
		// account) shows as Carbynetech on the calendar too, so it also counts as a repeat.
		var internalIds = (await repository.GetAccountsAsync(ct))
			.Where(a => a.AccountType == AccountType.Internal)
			.Select(a => a.AccountId)
			.ToHashSet();

		XLWorkbook workbook;
		try
		{
			workbook = new XLWorkbook(file);
		}
		catch (Exception)
		{
			throw new BusinessRuleException("This file could not be read. Please download the template, fill it in and upload it as an Excel (.xlsx) file.");
		}

		using (workbook)
		{
			var sheet = workbook.Worksheet(1);
			foreach (var excelRow in sheet.RowsUsed())
			{
				var rowNumber = excelRow.RowNumber();
				if (rowNumber == 1) continue; // header

				var name = excelRow.Cell(2).GetString().Trim();
				var location = excelRow.Cell(3).GetString().Trim();
				var clientName = excelRow.Cell(4).GetString().Trim();
				if (excelRow.Cell(1).IsEmpty() && name.Length == 0 && location.Length == 0 && clientName.Length == 0)
					continue; // empty line

				var problems = new List<string>();
				var date = ReadDate(excelRow.Cell(1));
				if (date is null)
					problems.Add(excelRow.Cell(1).IsEmpty() ? "Date is missing" : "Date is not in DD-MM-YYYY format");
				if (name.Length == 0) problems.Add("Holiday Name is missing");
				else if (name.Length > NameMaxLength) problems.Add($"Holiday Name is longer than {NameMaxLength} characters");
				if (location.Length == 0) location = DefaultLocation;
				else if (location.Length > LocationMaxLength) problems.Add($"Applies To is longer than {LocationMaxLength} characters");

				int? accountId = null;
				if (string.Equals(clientName, CompanyName, StringComparison.OrdinalIgnoreCase))
					clientName = ""; // Carbynetech = company-wide (no client), same as empty
				if (clientName.Length > 0)
				{
					if (clientsByName.TryGetValue(clientName, out var foundId)) accountId = foundId;
					else problems.Add($"client \"{clientName}\" is not in the client list");
				}

				if (problems.Count > 0)
				{
					errors.Add($"Row {rowNumber}: {string.Join("; ", problems)}.");
					continue;
				}

				var scope = clientName.Length > 0 ? clientName : "Carbynetech";
				var sameInFile = validRows.FirstOrDefault(r => r.Date == date!.Value && r.AccountId == accountId
					&& string.Equals(r.Location, location, StringComparison.OrdinalIgnoreCase));
				if (sameInFile.RowNumber != 0)
				{
					errors.Add($"Row {rowNumber}: same Date, Applies To and Client as row {sameInFile.RowNumber}.");
					continue;
				}
				var inApp = existing.FirstOrDefault(h => h.HolidayDate == date!.Value
					&& (h.AccountId == accountId || (accountId is null && h.AccountId is int hid && internalIds.Contains(hid)))
					&& string.Equals(h.Location, location, StringComparison.OrdinalIgnoreCase));
				if (inApp is not null)
				{
					errors.Add($"Row {rowNumber}: a holiday already exists on {date:dd-MM-yyyy} for {location} ({scope}) - \"{inApp.Name}\".");
					continue;
				}

				validRows.Add((date!.Value, name, location, accountId, rowNumber));
			}
		}

		if (errors.Count > 0) return new HolidayImportResultDto(0, errors);
		if (validRows.Count == 0) return new HolidayImportResultDto(0, ["The file has no holidays to upload."]);

		foreach (var row in validRows)
		{
			await repository.AddHolidayAsync(new Holiday
			{
				HolidayDate = row.Date,
				Name = row.Name,
				Location = row.Location,
				AccountId = row.AccountId,
				SourceSystem = "Manual", // same as a holiday added on screen
				SyncedAt = DateTime.UtcNow,
			}, ct);
		}
		await repository.SaveChangesAsync(ct);
		return new HolidayImportResultDto(validRows.Count, []);
	}

	/// <summary>The template's drop-down: Carbynetech first, then the clients (Customer accounts) A-Z.</summary>
	private async Task<List<string>> ClientNamesAsync(CancellationToken ct) =>
		new[] { CompanyName }.Concat((await repository.GetAccountsAsync(ct))
			.Where(a => a.AccountType == AccountType.Customer)
			.Select(a => a.Name?.Trim() ?? "")
			.Where(n => n.Length > 0 && !string.Equals(n, CompanyName, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
			.ToList();

	private static DateOnly? ReadDate(IXLCell cell)
	{
		if (cell.IsEmpty()) return null;
		if (cell.DataType == XLDataType.DateTime) return DateOnly.FromDateTime(cell.GetDateTime());
		var text = cell.GetString().Trim();
		return DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
			? date
			: null;
	}
}
