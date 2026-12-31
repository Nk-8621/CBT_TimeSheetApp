using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Meridian.Api.Controllers;

/// <summary>Reference data for the frontend's dropdowns/filters (open to any
/// authenticated user) plus the Master Data admin screen's mutations
/// (Departments/Accounts/Projects/Modules/Tasks/Holidays/Project Types -
/// Admin role only). The "Others" quick-add endpoints are the one exception -
/// any authenticated employee can call those from Add Task Line, not just
/// admins. Locations stay read-only. Departments, accounts and projects can
/// only be removed when nothing uses them (the service checks and says why).</summary>
[ApiController]
[Route("api/masterdata")]
[Authorize]
public class MasterDataController(IMasterDataService masterDataService, ICurrentUserService currentUser) : ControllerBase
{
	// ---- Reads (any authenticated user) ----

	[HttpGet("departments")]
	public async Task<IActionResult> GetDepartments(CancellationToken ct) =>
		Ok(await masterDataService.GetDepartmentsAsync(ct));

	[HttpGet("locations")]
	public async Task<IActionResult> GetLocations(CancellationToken ct) =>
		Ok(await masterDataService.GetLocationsAsync(ct));

	[HttpGet("accounts")]
	public async Task<IActionResult> GetAccounts(CancellationToken ct) =>
		Ok(await masterDataService.GetAccountsAsync(ct));

	[HttpGet("projects")]
	public async Task<IActionResult> GetProjects(CancellationToken ct) =>
		Ok(await masterDataService.GetProjectsAsync(ct));

	[HttpGet("modules")]
	public async Task<IActionResult> GetModules([FromQuery] int? projectId, CancellationToken ct) =>
		Ok(await masterDataService.GetModulesAsync(projectId, ct));

	[HttpGet("tasks")]
	public async Task<IActionResult> GetTasks([FromQuery] int? moduleId, CancellationToken ct) =>
		Ok(await masterDataService.GetTasksAsync(moduleId, ct));

	[HttpGet("holidays")]
	public async Task<IActionResult> GetHolidays(CancellationToken ct) =>
		Ok(await masterDataService.GetHolidaysAsync(ct));

	[HttpGet("project-types")]
	public async Task<IActionResult> GetProjectTypes(CancellationToken ct) =>
		Ok(await masterDataService.GetProjectTypesAsync(ct));

	[HttpGet("project-types/with-templates")]
	public async Task<IActionResult> GetProjectTypesWithTemplates(CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.GetProjectTypesWithTemplatesAsync(ct));
	}

	// PROJECT STAGE (Dec 2026): HR's stages per project type, for the
	// Project stage dropdown and the Project Templates screen.
	[HttpGet("project-types/stages")]
	public async Task<IActionResult> GetProjectTypeStages([FromQuery] int? projectTypeId, CancellationToken ct) =>
		Ok(await masterDataService.GetProjectTypeStagesAsync(projectTypeId, ct));

	[HttpGet("project-types/{projectTypeId:int}/template")]
	public async Task<IActionResult> GetProjectTypeWithTemplate(int projectTypeId, CancellationToken ct) =>
		Ok(await masterDataService.GetProjectTypeWithTemplateAsync(projectTypeId, ct));

	// ---- Project-wise resource allocation reporting (Admin only) ----

	[HttpGet("projects/resource-allocations")]
	public async Task<IActionResult> GetProjectResourceAllocations(CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.GetProjectResourceAllocationsAsync(ct));
	}

	[HttpGet("projects/{projectId:int}/allocated-employees")]
	public async Task<IActionResult> GetAllocatedEmployees(int projectId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.GetAllocatedEmployeesAsync(projectId, ct));
	}

	// ---- Self-service "Others" quick-add (any authenticated user, from the timesheet entry screen) ----

	[HttpPost("projects/quick-add")]
	public async Task<IActionResult> QuickAddProject([FromBody] QuickAddProjectRequest request, CancellationToken ct) =>
		Ok(await masterDataService.QuickAddProjectAsync(request, ct));

	[HttpPost("modules/quick-add")]
	public async Task<IActionResult> QuickAddModule([FromBody] QuickAddModuleRequest request, CancellationToken ct) =>
		Ok(await masterDataService.QuickAddModuleAsync(request, ct));

	[HttpPost("tasks/quick-add")]
	public async Task<IActionResult> QuickAddTask([FromBody] QuickAddTaskRequest request, CancellationToken ct) =>
		Ok(await masterDataService.QuickAddTaskAsync(request, ct));

	// ---- Mutations (Admin role only) ----

	[HttpPost("departments")]
	public async Task<IActionResult> CreateDepartment([FromBody] SaveDepartmentRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateDepartmentAsync(request, ct));
	}

	[HttpPut("departments/{departmentId:int}")]
	public async Task<IActionResult> UpdateDepartment(int departmentId, [FromBody] SaveDepartmentRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateDepartmentAsync(departmentId, request, ct));
	}

	[HttpPost("accounts")]
	public async Task<IActionResult> CreateAccount([FromBody] CreateAccountRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateAccountAsync(request, ct));
	}

	[HttpPut("accounts/{accountId:int}")]
	public async Task<IActionResult> UpdateAccount(int accountId, [FromBody] UpdateAccountRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateAccountAsync(accountId, request, ct));
	}

	[HttpPost("projects")]
	public async Task<IActionResult> CreateProject([FromBody] CreateProjectRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateProjectAsync(request, ct));
	}

	[HttpPut("projects/{projectId:int}")]
	public async Task<IActionResult> UpdateProject(int projectId, [FromBody] UpdateProjectRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateProjectAsync(projectId, request, ct));
	}

	// Explicit re-sync for a project that already has a Project Type set -
	// see IMasterDataService.SyncProjectModulesFromTemplateAsync's summary.
	[HttpPost("projects/{projectId:int}/sync-template")]
	public async Task<IActionResult> SyncProjectModulesFromTemplate(int projectId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.SyncProjectModulesFromTemplateAsync(projectId, ct));
	}

	[HttpPost("modules")]
	public async Task<IActionResult> CreateModule([FromBody] CreateModuleRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateModuleAsync(request, ct));
	}

	[HttpPut("modules/{moduleId:int}")]
	public async Task<IActionResult> UpdateModule(int moduleId, [FromBody] UpdateModuleRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateModuleAsync(moduleId, request, ct));
	}

	[HttpPost("tasks")]
	public async Task<IActionResult> CreateTask([FromBody] CreateTaskRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateTaskAsync(request, ct));
	}

	[HttpPut("tasks/{taskId:int}")]
	public async Task<IActionResult> UpdateTask(int taskId, [FromBody] UpdateTaskRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateTaskAsync(taskId, request, ct));
	}

	[HttpGet("modules/{moduleId:int}/usage")]
	public async Task<IActionResult> GetModuleUsage(int moduleId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.GetModuleUsageAsync(moduleId, ct));
	}

	/// <summary>Only while no timesheet line uses the module - otherwise 400
	/// with a message saying how many lines use it.</summary>
	[HttpDelete("modules/{moduleId:int}")]
	public async Task<IActionResult> DeleteModule(int moduleId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteModuleAsync(moduleId, ct);
		return NoContent();
	}

	[HttpGet("tasks/{taskId:int}/usage")]
	public async Task<IActionResult> GetTaskUsage(int taskId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.GetTaskUsageAsync(taskId, ct));
	}

	[HttpDelete("tasks/{taskId:int}")]
	public async Task<IActionResult> DeleteTask(int taskId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteTaskAsync(taskId, ct);
		return NoContent();
	}

	[HttpPost("holidays")]
	public async Task<IActionResult> CreateHoliday([FromBody] CreateHolidayRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateHolidayAsync(request, ct));
	}

	[HttpPut("holidays/{holidayId:int}")]
	public async Task<IActionResult> UpdateHoliday(int holidayId, [FromBody] UpdateHolidayRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateHolidayAsync(holidayId, request, ct));
	}

	// ---- REMOVE (Nov 2026): only when nothing uses the record (Admin only) ----

	[HttpDelete("departments/{departmentId:int}")]
	public async Task<IActionResult> DeleteDepartment(int departmentId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteDepartmentAsync(departmentId, ct);
		return NoContent();
	}

	[HttpDelete("accounts/{accountId:int}")]
	public async Task<IActionResult> DeleteAccount(int accountId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteAccountAsync(accountId, ct);
		return NoContent();
	}

	[HttpDelete("projects/{projectId:int}")]
	public async Task<IActionResult> DeleteProject(int projectId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteProjectAsync(projectId, ct);
		return NoContent();
	}

	[HttpDelete("holidays/{holidayId:int}")]
	public async Task<IActionResult> DeleteHoliday(int holidayId, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteHolidayAsync(holidayId, ct);
		return NoContent();
	}

	// ---- Project Type template management (Admin only) ----

	[HttpPost("project-types")]
	public async Task<IActionResult> CreateProjectType([FromBody] CreateProjectTypeRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateProjectTypeAsync(request, ct));
	}

	[HttpPut("project-types/{projectTypeId:int}")]
	public async Task<IActionResult> UpdateProjectType(int projectTypeId, [FromBody] UpdateProjectTypeRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateProjectTypeAsync(projectTypeId, request, ct));
	}

	/// <summary>Body is optional - a plain delete (no ReplacementProjectTypeId)
	/// fails with a clear error if any Project/Module still references this
	/// type instead of silently doing nothing.</summary>
	[HttpDelete("project-types/{projectTypeId:int}")]
	public async Task<IActionResult> DeleteProjectType(int projectTypeId, [FromBody] DeleteProjectTypeRequest? request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteProjectTypeAsync(projectTypeId, request ?? new DeleteProjectTypeRequest(null), ct);
		return NoContent();
	}

	[HttpPost("project-types/module-templates")]
	public async Task<IActionResult> CreateModuleTemplate([FromBody] CreateProjectTypeModuleTemplateRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateModuleTemplateAsync(request, ct));
	}

	[HttpPut("project-types/module-templates/{id:int}")]
	public async Task<IActionResult> UpdateModuleTemplate(int id, [FromBody] UpdateProjectTypeModuleTemplateRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateModuleTemplateAsync(id, request, ct));
	}

	[HttpDelete("project-types/module-templates/{id:int}")]
	public async Task<IActionResult> DeleteModuleTemplate(int id, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteModuleTemplateAsync(id, ct);
		return NoContent();
	}

	[HttpPost("project-types/task-templates")]
	public async Task<IActionResult> CreateTaskTemplate([FromBody] CreateProjectTypeTaskTemplateRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateTaskTemplateAsync(request, ct));
	}

	[HttpPut("project-types/task-templates/{id:int}")]
	public async Task<IActionResult> UpdateTaskTemplate(int id, [FromBody] UpdateProjectTypeTaskTemplateRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateTaskTemplateAsync(id, request, ct));
	}

	[HttpDelete("project-types/task-templates/{id:int}")]
	public async Task<IActionResult> DeleteTaskTemplate(int id, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteTaskTemplateAsync(id, ct);
		return NoContent();
	}

	// ---- PROJECT STAGE (Dec 2026): stage management (Admin only) ----

	[HttpPost("project-types/stages")]
	public async Task<IActionResult> CreateProjectTypeStage([FromBody] CreateProjectTypeStageRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.CreateProjectTypeStageAsync(request, ct));
	}

	[HttpPut("project-types/stages/{id:int}")]
	public async Task<IActionResult> UpdateProjectTypeStage(int id, [FromBody] UpdateProjectTypeStageRequest request, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		return Ok(await masterDataService.UpdateProjectTypeStageAsync(id, request, ct));
	}

	[HttpDelete("project-types/stages/{id:int}")]
	public async Task<IActionResult> DeleteProjectTypeStage(int id, CancellationToken ct)
	{
		if (!currentUser.IsAdmin) return Forbid();
		await masterDataService.DeleteProjectTypeStageAsync(id, ct);
		return NoContent();
	}
}
