using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

/// <summary>RESOURCE UTILISATION (Dec 2026): Insights > Resource Utilisation.
/// Who may open it: Common/ResourceUtilisationAccess.cs (empty list = admins).
/// GET api/resource-utilisation?year=2026</summary>
[ApiController]
[Route("api/resource-utilisation")]
[Authorize]
public class ResourceUtilisationController(IResourceUtilisationService resourceUtilisationService, ICurrentUserService currentUser)
	: MeridianControllerBase(currentUser)
{
	[HttpGet]
	public async Task<IActionResult> Get([FromQuery] int? year, CancellationToken ct)
	{
		// Only the people in Common/ResourceUtilisationAccess.cs for now (empty list = all admins).
		if (!Meridian.Application.Common.ResourceUtilisationAccess.Allows(CurrentUser.EmployeeCode, CurrentUser.IsAdmin)) return Forbid();
		var y = year ?? DateTime.Today.Year;
		if (y < 2020 || y > 2100) return BadRequest(new { title = "Year is out of range." });
		return Ok(await resourceUtilisationService.GetAsync(y, ct));
	}
}
