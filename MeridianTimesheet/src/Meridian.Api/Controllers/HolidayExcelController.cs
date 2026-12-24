using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

/// <summary>HOLIDAY UPLOAD (Dec 2026): Master Data -> Holiday Calendar - the Excel
/// template and the bulk upload. Admin only, like adding a holiday on screen.</summary>
[ApiController]
[Route("api/masterdata/holidays")]
[Authorize]
public class HolidayExcelController(IHolidayExcelService holidayExcelService, ICurrentUserService currentUser) : ControllerBase
{
	[HttpGet("template")]
	public async Task<IActionResult> DownloadTemplate(CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		var bytes = await holidayExcelService.GenerateTemplateAsync(ct);
		return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Holiday_Calendar_Template.xlsx");
	}

	/// <summary>Bulk holiday upload - nothing is saved if any row has a problem.</summary>
	[HttpPost("import")]
	public async Task<IActionResult> Import(IFormFile file, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		if (file is null || file.Length == 0)
			return BadRequest(new { title = "No file was uploaded." });

		await using var stream = file.OpenReadStream();
		return Ok(await holidayExcelService.ImportAsync(stream, ct));
	}
}
