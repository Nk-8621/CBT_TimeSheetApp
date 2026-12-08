using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

/// <summary>EFFECTIVE HOURS (Dec 2026): Insights > Effective Hours. Admin only.
/// GET  api/effective-hours?from=2026-11-30&amp;to=2026-12-06&amp;departmentId=4
/// POST api/effective-hours/upload?weekStart=2026-11-30 (multipart, field "file")
/// GET  api/effective-hours/uploads      (last 5 uploads)
/// GET  api/effective-hours/template     (blank Excel)</summary>
[ApiController]
[Route("api/effective-hours")]
[Authorize]
public class EffectiveHoursController(IEffectiveHoursService effectiveHoursService, ICurrentUserService currentUser)
	: MeridianControllerBase(currentUser)
{
	private const int HistoryCount = 5;

	[HttpGet]
	public async Task<IActionResult> Get([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] int? departmentId, CancellationToken ct)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		if (to < from) return BadRequest(new { title = "To date must be on or after From date." });
		if (to.DayNumber - from.DayNumber > 92) return BadRequest(new { title = "Please choose at most 3 months." });
		return Ok(await effectiveHoursService.GetAsync(from, to, departmentId, ct));
	}

	[HttpPost("upload")]
	[RequestSizeLimit(10_000_000)]
	public async Task<IActionResult> Upload([FromQuery] DateOnly weekStart, IFormFile file, CancellationToken ct)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		if (file is null || file.Length == 0) return BadRequest(new { title = "No file was uploaded." });
		if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
			return BadRequest(new { title = "Please upload the Excel file (.xlsx) from the template." });

		await using var stream = file.OpenReadStream();
		var result = await effectiveHoursService.ImportAsync(stream, file.FileName, CurrentUser.EmployeeCode!, weekStart, ct);
		return Ok(result);
	}

	[HttpGet("uploads")]
	public async Task<IActionResult> GetUploads(CancellationToken ct)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		return Ok(await effectiveHoursService.GetRecentUploadsAsync(HistoryCount, ct));
	}

	[HttpGet("template")]
	public IActionResult DownloadTemplate()
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		return File(effectiveHoursService.BuildTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Keka_Effective_Hours_Template.xlsx");
	}
}
