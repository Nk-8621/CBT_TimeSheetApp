using Meridian.Api.Auth;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

/// <summary>
/// ACT AS (testing, Nov 2026). Tells the frontend whether the signed-in
/// person may use the app as another employee, and who they are acting as.
/// The acting itself happens per request in CurrentUserService (header
/// X-Act-As-Employee); this endpoint only reports. Off unless the server sets
/// "Testing": { "ActAsEnabled": true }. To remove the feature: delete this
/// file, the Act as parts of CurrentUserService/ICurrentUserService and the
/// ACT AS block in Program.cs.
/// </summary>
[ApiController]
[Route("api/act-as")]
[Authorize]
public class ActAsController(
    ICurrentUserService currentUser,
    IEmployeeRepository employeeRepository,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        if (currentUser.RealEmployeeCode is null) return Unauthorized();
        var canActAs = currentUser is CurrentUserService service && service.CanActAs(employeeRepository, configuration);
        return Ok(new
        {
            enabled = CurrentUserService.IsActAsEnabled(configuration),
            canActAs,
            realEmployeeCode = currentUser.RealEmployeeCode,
            // Null when the header was refused (not allowed, or not an active employee).
            actingAs = currentUser.IsActingAs ? currentUser.EmployeeCode : null,
        });
    }
}
