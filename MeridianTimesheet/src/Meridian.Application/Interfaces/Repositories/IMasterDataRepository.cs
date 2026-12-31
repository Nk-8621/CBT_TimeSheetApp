using Meridian.Domain.Entities;

namespace Meridian.Application.Interfaces.Repositories;

/// <summary>Read-only access to reference/lookup data (departments, accounts,
/// projects, modules, tasks, holidays, project types). This data changes
/// rarely, so it's kept in one repository rather than several tiny ones.</summary>
public interface IMasterDataRepository
{
	// ---- Read (all entities) ----
	Task<IReadOnlyList<Department>> GetDepartmentsAsync(CancellationToken ct = default);
	Task<IReadOnlyList<Location>> GetLocationsAsync(CancellationToken ct = default);
	Task<IReadOnlyList<Account>> GetAccountsAsync(CancellationToken ct = default);
	Task<IReadOnlyList<Project>> GetProjectsAsync(CancellationToken ct = default);
	Task<IReadOnlyList<Module>> GetModulesAsync(int? projectId = null, CancellationToken ct = default);
	Task<IReadOnlyList<WorkTask>> GetTasksAsync(int? moduleId = null, CancellationToken ct = default);
	Task<IReadOnlyList<Holiday>> GetHolidaysAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default);
	Task<Holiday?> GetHolidayOnAsync(DateOnly date, int? accountId, CancellationToken ct = default);

	// ---- Project Type + its Module/Task template tree ----
	Task<IReadOnlyList<ProjectType>> GetProjectTypesAsync(CancellationToken ct = default);
	/// <summary>Every Project Type with its full Module/Task template tree
	/// loaded - backs the admin template-management screen's "all types at
	/// once" view.</summary>
	Task<IReadOnlyList<ProjectType>> GetProjectTypesWithTemplatesAsync(CancellationToken ct = default);
	Task<ProjectType?> GetProjectTypeByIdAsync(int projectTypeId, CancellationToken ct = default);
	Task<ProjectType?> GetProjectTypeByCodeAsync(string code, CancellationToken ct = default);
	Task<ProjectType?> GetProjectTypeWithTemplatesByIdAsync(int projectTypeId, CancellationToken ct = default);
	Task<ProjectTypeModuleTemplate?> GetModuleTemplateByIdAsync(int moduleTemplateId, CancellationToken ct = default);
	Task<ProjectTypeTaskTemplate?> GetTaskTemplateByIdAsync(int taskTemplateId, CancellationToken ct = default);

	/// <summary>Every Project / Module currently pointing at this Project Type -
	/// used to reassign them to a replacement type before it's deleted.</summary>
	Task<IReadOnlyList<Project>> GetProjectsByProjectTypeIdAsync(int projectTypeId, CancellationToken ct = default);
	Task<IReadOnlyList<Module>> GetModulesByProjectTypeIdAsync(int projectTypeId, CancellationToken ct = default);

	// ---- Get by ID (tracked - needed before an update) ----
	Task<Department?> GetDepartmentByIdAsync(int departmentId, CancellationToken ct = default);
	Task<Account?> GetAccountByIdAsync(int accountId, CancellationToken ct = default);
	Task<Account?> GetAccountByNameAsync(string name, CancellationToken ct = default);
	Task<Project?> GetProjectByIdAsync(int projectId, CancellationToken ct = default);
	Task<Module?> GetModuleByIdAsync(int moduleId, CancellationToken ct = default);
	Task<WorkTask?> GetTaskByIdAsync(int taskId, CancellationToken ct = default);
	Task<Holiday?> GetHolidayByIdAsync(int holidayId, CancellationToken ct = default);

	// ---- Mutations ----
	Task AddDepartmentAsync(Department department, CancellationToken ct = default);
	Task AddAccountAsync(Account account, CancellationToken ct = default);
	Task AddProjectAsync(Project project, CancellationToken ct = default);
	Task AddModuleAsync(Module module, CancellationToken ct = default);
	Task AddTaskAsync(WorkTask task, CancellationToken ct = default);
	Task AddHolidayAsync(Holiday holiday, CancellationToken ct = default);
	void RemoveHoliday(Holiday holiday);

	// ---- REMOVE (Nov 2026): what still uses a department / client / project ----
	/// <summary>Employees whose main or extra department this is.</summary>
	Task<int> CountEmployeesInDepartmentAsync(int departmentId, CancellationToken ct = default);
	Task<int> CountAccountsInDepartmentAsync(int departmentId, CancellationToken ct = default);
	Task<int> CountChildDepartmentsAsync(int departmentId, CancellationToken ct = default);
	Task<int> CountProjectsForAccountAsync(int accountId, CancellationToken ct = default);
	Task<int> CountEmployeesWithPrimaryAccountAsync(int accountId, CancellationToken ct = default);
	Task<int> CountHolidaysForAccountAsync(int accountId, CancellationToken ct = default);
	/// <summary>Custom week offs set up for the client plus employees added under them.</summary>
	Task<int> CountWeekOffsForAccountAsync(int accountId, CancellationToken ct = default);
	Task<int> CountTimeEntriesForProjectAsync(int projectId, CancellationToken ct = default);
	Task<int> CountUserStoriesForProjectAsync(int projectId, CancellationToken ct = default);
	Task<int> CountAllocationsForProjectAsync(int projectId, CancellationToken ct = default);
	void RemoveDepartment(Department department);
	void RemoveAccount(Account account);
	void RemoveProject(Project project);
	void RemoveModule(Module module);
	void RemoveTask(WorkTask task);
	Task AddProjectTypeAsync(ProjectType projectType, CancellationToken ct = default);
	void RemoveProjectType(ProjectType projectType);
	Task AddModuleTemplateAsync(ProjectTypeModuleTemplate template, CancellationToken ct = default);
	void RemoveModuleTemplate(ProjectTypeModuleTemplate template);
	Task AddTaskTemplateAsync(ProjectTypeTaskTemplate template, CancellationToken ct = default);
	void RemoveTaskTemplate(ProjectTypeTaskTemplate template);

	// ---- PROJECT STAGE (Dec 2026): HR's stages per Project Type ----
	/// <summary>All stages (or one type's), ordered by type then SortOrder.</summary>
	Task<IReadOnlyList<ProjectTypeStage>> GetProjectTypeStagesAsync(int? projectTypeId = null, CancellationToken ct = default);
	/// <summary>Tracked - the service mutates it for updates.</summary>
	Task<ProjectTypeStage?> GetProjectTypeStageByIdAsync(int stageId, CancellationToken ct = default);
	Task AddProjectTypeStageAsync(ProjectTypeStage stage, CancellationToken ct = default);
	void RemoveProjectTypeStage(ProjectTypeStage stage);
	/// <summary>Names of projects currently at this stage - a stage in use can't be removed.</summary>
	Task<IReadOnlyList<string>> GetProjectNamesUsingStageAsync(int stageId, CancellationToken ct = default);

	// ---- Project-wise resource allocation (admin reporting) ----
	/// <summary>Every Project with its EmployeeAllocations loaded (Employee NOT
	/// loaded) - enough to compute a headcount per project.</summary>
	Task<IReadOnlyList<Project>> GetProjectsWithAllocationsAsync(CancellationToken ct = default);
	/// <summary>One Project with its EmployeeAllocations AND each allocated
	/// Employee's Department loaded - backs the "who's on this project" drill-down.</summary>
	Task<Project?> GetProjectWithAllocationsByIdAsync(int projectId, CancellationToken ct = default);

	Task SaveChangesAsync(CancellationToken ct = default);
}
