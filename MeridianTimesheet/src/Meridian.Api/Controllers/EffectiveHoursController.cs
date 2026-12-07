using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

/// <summary>EFFECTIVE HOURS (Dec 2026): Master Data > Effective Hours. Admin only.
/// GET  api/effective-hours?from=2026-12-01&amp;to=2026-12-05&amp;departmentId=4
/// POST api/effective-hours/upload (multipart, field "file")</summary>
[ApiController]
[Route("api/effective-hours")]
[Authorize]
public class EffectiveHoursController(IEffectiveHoursService effectiveHoursService, ICurrentUserService currentUser)
	: MeridianControllerBase(currentUser)
{
	[HttpGet]
	public async Task<IActionResult> Get([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] int? departmentId, CancellationToken ct)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		if (to < from) return BadRequest(new { title = "To date must be on or after From date." });
		if (to.DayNumber - from.DayNumber > 366) return BadRequest(new { title = "Please choose at most one year." });
		return Ok(await effectiveHoursService.GetAsync(from, to, departmentId, ct));
	}

	[HttpPost("upload")]
	[RequestSizeLimit(10_000_000)]
	public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
	{
		if (!CurrentUser.IsAdmin) return Forbid();
		if (file is null || file.Length == 0) return BadRequest(new { title = "No file was uploaded." });
		if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
			return BadRequest(new { title = "Please upload the Excel file (.xlsx) from the template." });

		await using var stream = file.OpenReadStream();
		var result = await effectiveHoursService.ImportAsync(stream, file.FileName, CurrentUser.EmployeeCode!, ct);
		return Ok(result);
	}
}
