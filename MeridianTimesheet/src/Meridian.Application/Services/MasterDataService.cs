using Meridian.Application.Common;
using Meridian.Application.DTOs;
using Meridian.Application.Exceptions;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Entities;
using Meridian.Domain.Enums;

namespace Meridian.Application.Services;

public class MasterDataService(IMasterDataRepository repository, ITimeEntryRepository timeEntryRepository) : IMasterDataService
{
	/// <summary>Fixed, T&M, Consumption, NB-ValueAdd, NB-L&D, NB-Training, NB-Travel, Others.</summary>
	private static readonly string[] AllowedBillingTypes =
		["Fixed", "T&M", "Consumption", "NB-ValueAdd", "NB-L&D", "NB-Training", "NB-Travel", "Others"];

	/// <summary>Account new "Others"-created projects roll up to until admin
	/// assigns the real one.</summary>
	private const string PendingClassificationAccountName = "Pending Classification";

	public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(CancellationToken ct = default)
	{
		var departments = await repository.GetDepartmentsAsync(ct);
		return departments.Select(d => new DepartmentDto(d.DepartmentId, d.Code, d.Name, d.ParentDepartmentId)).ToList();
	}

	public async Task<IReadOnlyList<LocationDto>> GetLocationsAsync(CancellationToken ct = default)
	{
		var locations = await repository.GetLocationsAsync(ct);
		return locations.Select(l => new LocationDto(l.LocationId, l.Code, l.Name)).ToList();
	}

	public async Task<IReadOnlyList<AccountDto>> GetAccountsAsync(CancellationToken ct = default)
	{
		var accounts = await repository.GetAccountsAsync(ct);
		return accounts.Select(ToDto).ToList();
	}

	public async Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(CancellationToken ct = default)
	{
		var projects = await repository.GetProjectsAsync(ct);
		return projects.Select(ToDto).ToList();
	}

	public async Task<IReadOnlyList<ModuleDto>> GetModulesAsync(int? projectId = null, CancellationToken ct = default)
	{
		var modules = await repository.GetModulesAsync(projectId, ct);
		return modules.Select(ToDto).ToList();
	}

	public async Task<IReadOnlyList<WorkTaskDto>> GetTasksAsync(int? moduleId = null, CancellationToken ct = default)
	{
		var tasks = await repository.GetTasksAsync(moduleId, ct);
		return tasks.Select(ToDto).ToList();
	}

	public async Task<IReadOnlyList<HolidayDto>> GetHolidaysAsync(CancellationToken ct = default)
	{
		var holidays = await repository.GetHolidaysAsync(ct: ct);
		return holidays.Select(ToDto).ToList();
	}

	// ---- Project Type + templates ----

	public async Task<IReadOnlyList<ProjectTypeDto>> GetProjectTypesAsync(CancellationToken ct = default)
	{
		var types = await repository.GetProjectTypesAsync(ct);
		return types.Select(t => new ProjectTypeDto(t.ProjectTypeId, t.Code, t.Name)).ToList();
	}

	public async Task<IReadOnlyList<ProjectTypeWithTemplateDto>> GetProjectTypesWithTemplatesAsync(CancellationToken ct = default)
	{
		var types = await repository.GetProjectTypesWithTemplatesAsync(ct);
		return types.Select(ToTemplateDto).ToList();
	}

	public async Task<ProjectTypeWithTemplateDto> GetProjectTypeWithTemplateAsync(int projectTypeId, CancellationToken ct = default)
	{
		var type = await repository.GetProjectTypeWithTemplatesByIdAsync(projectTypeId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectType), projectTypeId);
		return ToTemplateDto(type);
	}

	public async Task<ProjectTypeDto> CreateProjectTypeAsync(CreateProjectTypeRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
			throw new BusinessRuleException("Project Type code and name are both required.");

		var existing = await repository.GetProjectTypesAsync(ct);
		if (existing.Any(t => string.Equals(t.Code, request.Code, StringComparison.OrdinalIgnoreCase)))
			throw new BusinessRuleException($"A Project Type with code \"{request.Code}\" already exists.");

		var projectType = new ProjectType { Code = request.Code.ToUpperInvariant(), Name = request.Name };
		await repository.AddProjectTypeAsync(projectType, ct);
		await repository.SaveChangesAsync(ct);
		return new ProjectTypeDto(projectType.ProjectTypeId, projectType.Code, projectType.Name);
	}

	public async Task<ProjectTypeDto> UpdateProjectTypeAsync(int projectTypeId, UpdateProjectTypeRequest request, CancellationToken ct = default)
	{
		var projectType = await repository.GetProjectTypeByIdAsync(projectTypeId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectType), projectTypeId);

		if (request.Code is not null)
		{
			var existing = await repository.GetProjectTypesAsync(ct);
			if (existing.Any(t => t.ProjectTypeId != projectTypeId && string.Equals(t.Code, request.Code, StringComparison.OrdinalIgnoreCase)))
				throw new BusinessRuleException($"A Project Type with code \"{request.Code}\" already exists.");
			projectType.Code = request.Code.ToUpperInvariant();
		}
		if (request.Name is not null) projectType.Name = request.Name;

		await repository.SaveChangesAsync(ct);
		return new ProjectTypeDto(projectType.ProjectTypeId, projectType.Code, projectType.Name);
	}

	public async Task DeleteProjectTypeAsync(int projectTypeId, DeleteProjectTypeRequest request, CancellationToken ct = default)
	{
		var projectType = await repository.GetProjectTypeByIdAsync(projectTypeId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectType), projectTypeId);

		var referencingProjects = await repository.GetProjectsByProjectTypeIdAsync(projectTypeId, ct);
		var referencingModules = await repository.GetModulesByProjectTypeIdAsync(projectTypeId, ct);

		if (referencingProjects.Count > 0 || referencingModules.Count > 0)
		{
			if (request.ReplacementProjectTypeId is int replacementId)
			{
				if (replacementId == projectTypeId)
					throw new BusinessRuleException("The replacement Project Type must be different from the one being deleted.");
				_ = await repository.GetProjectTypeByIdAsync(replacementId, ct)
					?? throw new EntityNotFoundException(nameof(ProjectType), replacementId);

				foreach (var project in referencingProjects)
				{
					project.ProjectTypeId = replacementId;
					project.ProjectStageId = null; // PROJECT STAGE (Dec 2026): stages belong to the old type
				}
				foreach (var module in referencingModules) module.ProjectTypeId = replacementId;
			}
			else
			{
				throw new BusinessRuleException(
					$"Project Type \"{projectType.Name}\" is still used by {referencingProjects.Count} project(s) and {referencingModules.Count} module(s). " +
					"Supply a ReplacementProjectTypeId to reassign them first.");
			}
		}

		repository.RemoveProjectType(projectType);
		await repository.SaveChangesAsync(ct);
	}

	public async Task<ProjectTypeModuleTemplateDto> CreateModuleTemplateAsync(CreateProjectTypeModuleTemplateRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name))
			throw new BusinessRuleException("Module template name is required.");
		_ = await repository.GetProjectTypeByIdAsync(request.ProjectTypeId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectType), request.ProjectTypeId);

		var template = new ProjectTypeModuleTemplate { ProjectTypeId = request.ProjectTypeId, Name = request.Name, SortOrder = request.SortOrder };
		await repository.AddModuleTemplateAsync(template, ct);
		await repository.SaveChangesAsync(ct);
		return new ProjectTypeModuleTemplateDto(template.ProjectTypeModuleTemplateId, template.Name, template.SortOrder, []);
	}

	public async Task<ProjectTypeModuleTemplateDto> UpdateModuleTemplateAsync(int moduleTemplateId, UpdateProjectTypeModuleTemplateRequest request, CancellationToken ct = default)
	{
		var template = await repository.GetModuleTemplateByIdAsync(moduleTemplateId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectTypeModuleTemplate), moduleTemplateId);

		if (request.Name is not null) template.Name = request.Name;
		if (request.SortOrder is int sort) template.SortOrder = sort;
		await repository.SaveChangesAsync(ct);
		return new ProjectTypeModuleTemplateDto(template.ProjectTypeModuleTemplateId, template.Name, template.SortOrder, []);
	}

	public async Task DeleteModuleTemplateAsync(int moduleTemplateId, CancellationToken ct = default)
	{
		var template = await repository.GetModuleTemplateByIdAsync(moduleTemplateId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectTypeModuleTemplate), moduleTemplateId);
		repository.RemoveModuleTemplate(template);
		await repository.SaveChangesAsync(ct);
	}

	public async Task<ProjectTypeTaskTemplateDto> CreateTaskTemplateAsync(CreateProjectTypeTaskTemplateRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name))
			throw new BusinessRuleException("Task template name is required.");
		_ = await repository.GetModuleTemplateByIdAsync(request.ProjectTypeModuleTemplateId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectTypeModuleTemplate), request.ProjectTypeModuleTemplateId);

		var template = new ProjectTypeTaskTemplate { ProjectTypeModuleTemplateId = request.ProjectTypeModuleTemplateId, Name = request.Name, SortOrder = request.SortOrder };
		await repository.AddTaskTemplateAsync(template, ct);
		await repository.SaveChangesAsync(ct);
		return new ProjectTypeTaskTemplateDto(template.ProjectTypeTaskTemplateId, template.Name, template.SortOrder);
	}

	public async Task<ProjectTypeTaskTemplateDto> UpdateTaskTemplateAsync(int taskTemplateId, UpdateProjectTypeTaskTemplateRequest request, CancellationToken ct = default)
	{
		var template = await repository.GetTaskTemplateByIdAsync(taskTemplateId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectTypeTaskTemplate), taskTemplateId);

		if (request.Name is not null) template.Name = request.Name;
		if (request.SortOrder is int sort) template.SortOrder = sort;
		await repository.SaveChangesAsync(ct);
		return new ProjectTypeTaskTemplateDto(template.ProjectTypeTaskTemplateId, template.Name, template.SortOrder);
	}

	public async Task DeleteTaskTemplateAsync(int taskTemplateId, CancellationToken ct = default)
	{
		var template = await repository.GetTaskTemplateByIdAsync(taskTemplateId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectTypeTaskTemplate), taskTemplateId);
		repository.RemoveTaskTemplate(template);
		await repository.SaveChangesAsync(ct);
	}

	// ---- PROJECT STAGE (Dec 2026): HR's stages per Project Type ----

	private const int StageNameMaxLength = 150;
	private const int StageDescriptionMaxLength = 500;

	public async Task<IReadOnlyList<ProjectTypeStageDto>> GetProjectTypeStagesAsync(int? projectTypeId = null, CancellationToken ct = default)
	{
		var stages = await repository.GetProjectTypeStagesAsync(projectTypeId, ct);
		return stages.Select(ToDto).ToList();
	}

	public async Task<ProjectTypeStageDto> CreateProjectTypeStageAsync(CreateProjectTypeStageRequest request, CancellationToken ct = default)
	{
		_ = await repository.GetProjectTypeByIdAsync(request.ProjectTypeId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectType), request.ProjectTypeId);

		var name = CleanStageName(request.Name);
		var stages = await repository.GetProjectTypeStagesAsync(request.ProjectTypeId, ct);
		if (stages.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
			throw new BusinessRuleException($"This project type already has a stage called \"{name}\".");

		var stage = new ProjectTypeStage
		{
			ProjectTypeId = request.ProjectTypeId,
			Name = name,
			Description = CleanStageDescription(request.Description),
			SortOrder = request.SortOrder ?? (stages.Count == 0 ? 1 : stages.Max(s => s.SortOrder) + 1),
		};
		await repository.AddProjectTypeStageAsync(stage, ct);
		await repository.SaveChangesAsync(ct);
		return ToDto(stage);
	}

	public async Task<ProjectTypeStageDto> UpdateProjectTypeStageAsync(int stageId, UpdateProjectTypeStageRequest request, CancellationToken ct = default)
	{
		var stage = await repository.GetProjectTypeStageByIdAsync(stageId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectTypeStage), stageId);

		if (request.Name is not null)
		{
			var name = CleanStageName(request.Name);
			var stages = await repository.GetProjectTypeStagesAsync(stage.ProjectTypeId, ct);
			if (stages.Any(s => s.ProjectTypeStageId != stageId && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
				throw new BusinessRuleException($"This project type already has a stage called \"{name}\".");
			stage.Name = name;
		}
		if (request.Description is not null) stage.Description = CleanStageDescription(request.Description);
		if (request.SortOrder is int sort) stage.SortOrder = sort;

		await repository.SaveChangesAsync(ct);
		return ToDto(stage);
	}

	/// <summary>A stage that a project is currently at can't be removed -
	/// the error names those projects so admin can move them first.</summary>
	public async Task DeleteProjectTypeStageAsync(int stageId, CancellationToken ct = default)
	{
		var stage = await repository.GetProjectTypeStageByIdAsync(stageId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectTypeStage), stageId);

		var usedBy = await repository.GetProjectNamesUsingStageAsync(stageId, ct);
		if (usedBy.Count > 0)
		{
			var names = string.Join(", ", usedBy.Take(5)) + (usedBy.Count > 5 ? $" and {usedBy.Count - 5} more" : "");
			throw new BusinessRuleException($"Stage \"{stage.Name}\" is set on {usedBy.Count} project(s): {names}. Change their stage first.");
		}

		repository.RemoveProjectTypeStage(stage);
		await repository.SaveChangesAsync(ct);
	}

	private static string CleanStageName(string? raw)
	{
		var name = (raw ?? "").Trim();
		if (name.Length == 0) throw new BusinessRuleException("Enter the stage name.");
		if (name.Length > StageNameMaxLength) throw new BusinessRuleException($"Stage name can be at most {StageNameMaxLength} characters.");
		return name;
	}

	/// <summary>Blank = no description.</summary>
	private static string? CleanStageDescription(string? raw)
	{
		var description = raw?.Trim();
		if (string.IsNullOrEmpty(description)) return null;
		if (description.Length > StageDescriptionMaxLength)
			throw new BusinessRuleException($"Stage description can be at most {StageDescriptionMaxLength} characters.");
		return description;
	}

	private static ProjectTypeStageDto ToDto(ProjectTypeStage s) =>
		new(s.ProjectTypeStageId, s.ProjectTypeId, s.Name, s.Description, s.SortOrder);

	// ---- Department ----

	public async Task<DepartmentDto> CreateDepartmentAsync(SaveDepartmentRequest request, CancellationToken ct = default)
	{
		var (code, name) = await ValidateDepartmentAsync(null, request, ct);

		var department = new Department
		{
			Code = code,
			Name = name,
			ParentDepartmentId = request.ParentDepartmentId,
			CreatedAt = DateTime.UtcNow,
		};
		await repository.AddDepartmentAsync(department, ct);
		await repository.SaveChangesAsync(ct);
		return ToDto(department);
	}

	public async Task<DepartmentDto> UpdateDepartmentAsync(int departmentId, SaveDepartmentRequest request, CancellationToken ct = default)
	{
		var department = await repository.GetDepartmentByIdAsync(departmentId, ct)
			?? throw new EntityNotFoundException(nameof(Department), departmentId);

		var (code, name) = await ValidateDepartmentAsync(departmentId, request, ct);

		department.Code = code;
		department.Name = name;
		department.ParentDepartmentId = request.ParentDepartmentId;
		department.UpdatedAt = DateTime.UtcNow;

		await repository.SaveChangesAsync(ct);
		return ToDto(department);
	}

	/// <summary>Checks a create/edit and returns the cleaned-up code (upper
	/// case) and name. Departments nest only one level deep (e.g. "SAP" >
	/// "SAP > Technical"), so a parent must itself be top-level, and a
	/// department that already has sub-departments can't be put under another.
	/// departmentId is null for a new department.</summary>
	private async Task<(string Code, string Name)> ValidateDepartmentAsync(int? departmentId, SaveDepartmentRequest request, CancellationToken ct)
	{
		var code = request.Code?.Trim().ToUpperInvariant() ?? "";
		var name = request.Name?.Trim() ?? "";

		if (code.Length == 0 || name.Length == 0)
			throw new BusinessRuleException("Department code and name are both required.");
		if (code.Length > 30)
			throw new BusinessRuleException("Department code can be at most 30 characters.");
		if (name.Length > 100)
			throw new BusinessRuleException("Department name can be at most 100 characters.");

		var departments = await repository.GetDepartmentsAsync(ct);
		var others = departments.Where(d => d.DepartmentId != departmentId).ToList();

		if (others.Any(d => string.Equals(d.Code, code, StringComparison.OrdinalIgnoreCase)))
			throw new BusinessRuleException($"Another department already uses the code \"{code}\".");

		if (request.ParentDepartmentId is int parentId)
		{
			if (parentId == departmentId)
				throw new BusinessRuleException("A department can't be its own parent.");

			var parent = others.FirstOrDefault(d => d.DepartmentId == parentId)
				?? throw new EntityNotFoundException(nameof(Department), parentId);
			if (parent.ParentDepartmentId is not null)
				throw new BusinessRuleException($"\"{parent.Name}\" is already a sub-department, so it can't have sub-departments of its own.");

			var hasChildren = departmentId is not null && departments.Any(d => d.ParentDepartmentId == departmentId);
			if (hasChildren)
				throw new BusinessRuleException("This department has sub-departments, so it can't be placed under another department.");
		}

		return (code, name);
	}

	private static DepartmentDto ToDto(Department department) =>
		new(department.DepartmentId, department.Code, department.Name, department.ParentDepartmentId);

	// ---- Account ----

	public async Task<AccountDto> CreateAccountAsync(CreateAccountRequest request, CancellationToken ct = default)
	{
		var accountType = ParseAccountType(request.AccountType);
		await RequireDepartmentExistsAsync(request.DepartmentId, ct);

		var account = new Account
		{
			Name = request.Name,
			DepartmentId = request.DepartmentId,
			AccountType = accountType,
			WeekOffDays = request.WeekOffDays is null ? "Sat,Sun" : ReadAccountWeekOffDays(request.WeekOffDays),
			CreatedAt = DateTime.UtcNow,
		};
		await repository.AddAccountAsync(account, ct);
		await repository.SaveChangesAsync(ct);
		return ToDto(account);
	}

	public async Task<AccountDto> UpdateAccountAsync(int accountId, UpdateAccountRequest request, CancellationToken ct = default)
	{
		var account = await repository.GetAccountByIdAsync(accountId, ct)
			?? throw new EntityNotFoundException(nameof(Account), accountId);

		if (request.Name is not null) account.Name = request.Name;
		if (request.DepartmentId is int deptId) { await RequireDepartmentExistsAsync(deptId, ct); account.DepartmentId = deptId; }
		if (request.AccountType is not null) account.AccountType = ParseAccountType(request.AccountType);
		if (request.WeekOffDays is not null) account.WeekOffDays = ReadAccountWeekOffDays(request.WeekOffDays);
		account.UpdatedAt = DateTime.UtcNow;

		await repository.SaveChangesAsync(ct);
		return ToDto(account);
	}

	// ---- Project ----

	public async Task<ProjectDto> CreateProjectAsync(CreateProjectRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Code))
			throw new BusinessRuleException("Project name and code are both required.");
		RequireValidBillingType(request.BillingType);
		RequireValidDefaultBillable(request.DefaultBillable);
		// PROJECT DATES (Nov 2026): Start Date required for new projects, End Date optional.
		if (request.StartDate is null)
			throw new BusinessRuleException("Enter the project's start date.");
		CheckProjectDates(request.StartDate, request.EndDate);

		var existingProjects = await repository.GetProjectsAsync(ct);
		if (existingProjects.Any(p => string.Equals(p.Code, request.Code, StringComparison.OrdinalIgnoreCase)))
			throw new BusinessRuleException($"A project with code \"{request.Code}\" already exists.");

		_ = await repository.GetAccountByIdAsync(request.AccountId, ct)
			?? throw new EntityNotFoundException(nameof(Account), request.AccountId);

		if (request.ProjectTypeId is int typeId)
			_ = await repository.GetProjectTypeByIdAsync(typeId, ct)
				?? throw new EntityNotFoundException(nameof(ProjectType), typeId);
		// PROJECT STAGE (Dec 2026): optional, must be one of the type's stages.
		if (request.ProjectStageId is int stageId)
			await RequireStageOfTypeAsync(stageId, request.ProjectTypeId, ct);

		var project = new Project
		{
			Name = request.Name,
			Code = request.Code.ToUpperInvariant(),
			AccountId = request.AccountId,
			DefaultBillable = request.DefaultBillable,
			IsActive = true,
			CreatedAt = DateTime.UtcNow,
			ProjectTypeId = request.ProjectTypeId,
			ProjectTech = request.ProjectTech,
			BillingType = request.BillingType,
			CustomerPO = request.CustomerPO,
			Notes = request.Notes,
			ProjectLeadEmployeeId = request.ProjectLeadEmployeeId,
			ProjectManagerEmployeeId = request.ProjectManagerEmployeeId,
			DeliveryHeadEmployeeId = request.DeliveryHeadEmployeeId,
			StartDate = request.StartDate,
			EndDate = request.EndDate,
			ProjectStageId = request.ProjectStageId,
		};
		await repository.AddProjectAsync(project, ct);
		await repository.SaveChangesAsync(ct);

		// PROJECT STAGE (Dec 2026): no Modules/Tasks are generated from the
		// type's template any more. Story entries create the project's
		// "General" module/task the first time they need it.

		var created = await repository.GetProjectByIdAsync(project.ProjectId, ct) ?? project;
		return ToDto(created);
	}

	public async Task<ProjectDto> UpdateProjectAsync(int projectId, UpdateProjectRequest request, CancellationToken ct = default)
	{
		var project = await repository.GetProjectByIdAsync(projectId, ct)
			?? throw new EntityNotFoundException(nameof(Project), projectId);

		if (request.AccountId is int accId)
		{
			_ = await repository.GetAccountByIdAsync(accId, ct) ?? throw new EntityNotFoundException(nameof(Account), accId);
			project.AccountId = accId;
		}
		if (request.Name is not null) project.Name = request.Name;
		if (request.Code is not null)
		{
			var existing = await repository.GetProjectsAsync(ct);
			if (existing.Any(p => p.ProjectId != projectId && string.Equals(p.Code, request.Code, StringComparison.OrdinalIgnoreCase)))
				throw new BusinessRuleException($"A project with code \"{request.Code}\" already exists.");
			project.Code = request.Code.ToUpperInvariant();
		}
		if (request.DefaultBillable is string defaultBillable)
		{
			RequireValidDefaultBillable(defaultBillable);
			project.DefaultBillable = defaultBillable;
		}
		if (request.IsActive is bool active) project.IsActive = active;
		if (request.ProjectTech is not null) project.ProjectTech = request.ProjectTech;
		if (request.BillingType is not null)
		{
			RequireValidBillingType(request.BillingType);
			project.BillingType = request.BillingType;
		}
		if (request.CustomerPO is not null) project.CustomerPO = request.CustomerPO;
		if (request.Notes is not null) project.Notes = request.Notes;
		if (request.NeedsReview is bool needsReview) project.NeedsReview = needsReview;
		if (request.ProjectLeadEmployeeId is int leadId) project.ProjectLeadEmployeeId = leadId;
		if (request.ProjectManagerEmployeeId is int mgrId) project.ProjectManagerEmployeeId = mgrId;
		if (request.DeliveryHeadEmployeeId is int dhId) project.DeliveryHeadEmployeeId = dhId;
		// PROJECT DATES (Nov 2026)
		if (request.StartDate is DateOnly startDate) project.StartDate = startDate;
		if (request.EndDate is DateOnly endDate) project.EndDate = endDate;
		if (request.ClearEndDate) project.EndDate = null;
		CheckProjectDates(project.StartDate, project.EndDate);
		project.UpdatedAt = DateTime.UtcNow;

		// Retroactive classification: ONLY takes effect the moment a project
		// that never had a Project Type gets one (an older project, or one
		// created without one). Once set, this can never change it again -
		// the Module/Task template has already been applied and shouldn't
		// silently change out from under an in-flight project.
		// PROJECT STAGE (Dec 2026): no longer merges the type's template
		// Modules/Tasks in.
		if (request.ProjectTypeId is int newTypeId && project.ProjectTypeId is null)
		{
			_ = await repository.GetProjectTypeByIdAsync(newTypeId, ct)
				?? throw new EntityNotFoundException(nameof(ProjectType), newTypeId);
			project.ProjectTypeId = newTypeId;
		}

		// PROJECT STAGE (Dec 2026): checked against the project's type (after
		// any type set just above).
		if (request.ClearProjectStage) project.ProjectStageId = null;
		else if (request.ProjectStageId is int newStageId)
		{
			await RequireStageOfTypeAsync(newStageId, project.ProjectTypeId, ct);
			project.ProjectStageId = newStageId;
		}

		await repository.SaveChangesAsync(ct);

		var updated = await repository.GetProjectByIdAsync(projectId, ct) ?? project;
		return ToDto(updated);
	}

	/// <summary>Explicit re-sync for a project that already has a Project
	/// Type - see IMasterDataService's summary. Same merge-only rule as the
	/// automatic sync in UpdateProjectAsync, just callable again later
	/// instead of only at the moment a type is first assigned.</summary>
	public async Task<ProjectDto> SyncProjectModulesFromTemplateAsync(int projectId, CancellationToken ct = default)
	{
		var project = await repository.GetProjectByIdAsync(projectId, ct)
			?? throw new EntityNotFoundException(nameof(Project), projectId);

		if (project.ProjectTypeId is not int typeId)
			throw new BusinessRuleException("This project has no Project Type set yet - nothing to sync from.");

		var projectType = await repository.GetProjectTypeWithTemplatesByIdAsync(typeId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectType), typeId);

		await MergeModulesFromTemplateAsync(project, projectType, ct);
		await repository.SaveChangesAsync(ct);

		var updated = await repository.GetProjectByIdAsync(projectId, ct) ?? project;
		return ToDto(updated);
	}

	// ---- Module ----

	public async Task<ModuleDto> CreateModuleAsync(CreateModuleRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name))
			throw new BusinessRuleException("Module name is required.");

		_ = await repository.GetProjectByIdAsync(request.ProjectId, ct)
			?? throw new EntityNotFoundException(nameof(Project), request.ProjectId);

		ProjectType? projectType = null;
		if (request.ProjectTypeId is int typeId)
			projectType = await repository.GetProjectTypeByIdAsync(typeId, ct)
				?? throw new EntityNotFoundException(nameof(ProjectType), typeId);

		await RequireNoDuplicateModuleNameAsync(request.ProjectId, request.Name, excludeModuleId: null, ct: ct);

		var module = new Module { Name = request.Name, ProjectId = request.ProjectId, ProjectTypeId = request.ProjectTypeId, CreatedAt = DateTime.UtcNow };
		await repository.AddModuleAsync(module, ct);
		await repository.SaveChangesAsync(ct);
		return new ModuleDto(module.ModuleId, module.ProjectId, module.Name, module.ProjectTypeId, projectType?.Code);
	}

	public async Task<ModuleDto> UpdateModuleAsync(int moduleId, UpdateModuleRequest request, CancellationToken ct = default)
	{
		var module = await repository.GetModuleByIdAsync(moduleId, ct)
			?? throw new EntityNotFoundException(nameof(Module), moduleId);

		if (request.Name is not null)
		{
			await RequireNoDuplicateModuleNameAsync(module.ProjectId, request.Name, excludeModuleId: moduleId, ct: ct);
			module.Name = request.Name;
		}

		var projectType = module.ProjectType;
		if (request.ProjectTypeId is int typeId)
		{
			projectType = await repository.GetProjectTypeByIdAsync(typeId, ct)
				?? throw new EntityNotFoundException(nameof(ProjectType), typeId);
			module.ProjectTypeId = typeId;
		}

		await repository.SaveChangesAsync(ct);
		return new ModuleDto(module.ModuleId, module.ProjectId, module.Name, module.ProjectTypeId, projectType?.Code);
	}

	/// <summary>Mirrors the DB's unique (ProjectId, Name) index (see
	/// ModuleConfiguration) as a friendly pre-check, so a duplicate module
	/// name under the same project surfaces as a clear 400 instead of a raw
	/// SQL error.</summary>
	private async Task RequireNoDuplicateModuleNameAsync(int projectId, string name, int? excludeModuleId, CancellationToken ct)
	{
		var existing = await repository.GetModulesAsync(projectId, ct);
		var clash = existing.Any(m =>
			m.ModuleId != excludeModuleId
			&& string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

		if (clash)
			throw new BusinessRuleException($"A module named '{name}' already exists for this project.");
	}

	// ---- Task ----

	public async Task<WorkTaskDto> CreateTaskAsync(CreateTaskRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name))
			throw new BusinessRuleException("Task name is required.");

		_ = await repository.GetModuleByIdAsync(request.ModuleId, ct)
			?? throw new EntityNotFoundException(nameof(Module), request.ModuleId);

		await RequireNoDuplicateTaskNameAsync(request.ModuleId, request.Name, excludeTaskId: null, ct: ct);

		var task = new WorkTask { Name = request.Name, ModuleId = request.ModuleId, CreatedAt = DateTime.UtcNow };
		await repository.AddTaskAsync(task, ct);
		await repository.SaveChangesAsync(ct);
		return ToDto(task);
	}

	public async Task<WorkTaskDto> UpdateTaskAsync(int taskId, UpdateTaskRequest request, CancellationToken ct = default)
	{
		var task = await repository.GetTaskByIdAsync(taskId, ct)
			?? throw new EntityNotFoundException(nameof(WorkTask), taskId);

		if (request.Name is not null)
		{
			await RequireNoDuplicateTaskNameAsync(task.ModuleId, request.Name, excludeTaskId: taskId, ct: ct);
			task.Name = request.Name;
		}
		await repository.SaveChangesAsync(ct);
		return ToDto(task);
	}

	// ---- Usage + delete ----

	public async Task<MasterDataUsageDto> GetModuleUsageAsync(int moduleId, CancellationToken ct = default)
	{
		_ = await repository.GetModuleByIdAsync(moduleId, ct)
			?? throw new EntityNotFoundException(nameof(Module), moduleId);
		return new MasterDataUsageDto(await timeEntryRepository.CountForModuleAsync(moduleId, ct));
	}

	public async Task<MasterDataUsageDto> GetTaskUsageAsync(int taskId, CancellationToken ct = default)
	{
		_ = await repository.GetTaskByIdAsync(taskId, ct)
			?? throw new EntityNotFoundException(nameof(WorkTask), taskId);
		return new MasterDataUsageDto(await timeEntryRepository.CountForTaskAsync(taskId, ct));
	}

	public async Task DeleteModuleAsync(int moduleId, CancellationToken ct = default)
	{
		var module = await repository.GetModuleByIdAsync(moduleId, ct)
			?? throw new EntityNotFoundException(nameof(Module), moduleId);

		var usedByLines = await timeEntryRepository.CountForModuleAsync(moduleId, ct);
		if (usedByLines > 0)
			throw new BusinessRuleException(
				$"Module \"{module.Name}\" can't be deleted — it's used in {usedByLines} timesheet line(s). You can still rename it.");

		// Task -> Module is ON DELETE RESTRICT, so the module's tasks go first.
		// None of them can have lines either (a line always records both).
		var tasks = await repository.GetTasksAsync(moduleId, ct);
		foreach (var task in tasks)
		{
			var trackedTask = await repository.GetTaskByIdAsync(task.TaskId, ct);
			if (trackedTask is not null) repository.RemoveTask(trackedTask);
		}
		repository.RemoveModule(module);
		await repository.SaveChangesAsync(ct);
	}

	public async Task DeleteTaskAsync(int taskId, CancellationToken ct = default)
	{
		var task = await repository.GetTaskByIdAsync(taskId, ct)
			?? throw new EntityNotFoundException(nameof(WorkTask), taskId);

		var usedByLines = await timeEntryRepository.CountForTaskAsync(taskId, ct);
		if (usedByLines > 0)
			throw new BusinessRuleException(
				$"Task type \"{task.Name}\" can't be deleted — it's used in {usedByLines} timesheet line(s). You can still rename it.");

		repository.RemoveTask(task);
		await repository.SaveChangesAsync(ct);
	}

	/// <summary>Mirrors the DB's unique (ModuleId, Name) index (see
	/// WorkTaskConfiguration) as a friendly pre-check, so a duplicate task
	/// name under the same module surfaces as a clear 400 instead of a raw
	/// SQL error.</summary>
	private async Task RequireNoDuplicateTaskNameAsync(int moduleId, string name, int? excludeTaskId, CancellationToken ct)
	{
		var existing = await repository.GetTasksAsync(moduleId, ct);
		var clash = existing.Any(t =>
			t.TaskId != excludeTaskId
			&& string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

		if (clash)
			throw new BusinessRuleException($"A task named '{name}' already exists under this module.");
	}

	// ---- Quick add ("Others" self-service, from the timesheet entry screen) ----

	public async Task<ProjectDto> QuickAddProjectAsync(QuickAddProjectRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name))
			throw new BusinessRuleException("Project name is required.");

		var pendingAccount = await GetOrCreatePendingClassificationAccountAsync(ct);
		var code = await GenerateNextPendingProjectCodeAsync(ct);

		var project = new Project
		{
			Name = request.Name,
			Code = code,
			AccountId = pendingAccount.AccountId,
			DefaultBillable = "NonBillable",
			IsActive = true,
			NeedsReview = true,
			CreatedAt = DateTime.UtcNow,
		};
		await repository.AddProjectAsync(project, ct);
		await repository.SaveChangesAsync(ct);

		var created = await repository.GetProjectByIdAsync(project.ProjectId, ct) ?? project;
		return ToDto(created);
	}

	public async Task<ModuleDto> QuickAddModuleAsync(QuickAddModuleRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name))
			throw new BusinessRuleException("Module name is required.");
		_ = await repository.GetProjectByIdAsync(request.ProjectId, ct)
			?? throw new EntityNotFoundException(nameof(Project), request.ProjectId);

		// An employee typing a name that already exists under this project
		// almost always means "that one" - hand it back instead of tripping the
		// unique (ProjectId, Name) index, which surfaced as a raw 500 before.
		var name = request.Name.Trim();
		var existing = (await repository.GetModulesAsync(request.ProjectId, ct))
			.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
		if (existing is not null) return ToDto(existing);

		var module = new Module { Name = name, ProjectId = request.ProjectId, CreatedAt = DateTime.UtcNow };
		await repository.AddModuleAsync(module, ct);
		await repository.SaveChangesAsync(ct);
		return new ModuleDto(module.ModuleId, module.ProjectId, module.Name, null, null);
	}

	public async Task<WorkTaskDto> QuickAddTaskAsync(QuickAddTaskRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name))
			throw new BusinessRuleException("Task name is required.");
		_ = await repository.GetModuleByIdAsync(request.ModuleId, ct)
			?? throw new EntityNotFoundException(nameof(Module), request.ModuleId);

		// Same reuse-don't-duplicate rule as QuickAddModuleAsync above.
		var name = request.Name.Trim();
		var existing = (await repository.GetTasksAsync(request.ModuleId, ct))
			.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
		if (existing is not null) return ToDto(existing);

		var task = new WorkTask { Name = name, ModuleId = request.ModuleId, CreatedAt = DateTime.UtcNow };
		await repository.AddTaskAsync(task, ct);
		await repository.SaveChangesAsync(ct);
		return ToDto(task);
	}

	// ---- Holiday ----

	public async Task<HolidayDto> CreateHolidayAsync(CreateHolidayRequest request, CancellationToken ct = default)
	{
		if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Location))
			throw new BusinessRuleException("Holiday name and location are both required.");

		if (request.AccountId is int accId)
			_ = await repository.GetAccountByIdAsync(accId, ct) ?? throw new EntityNotFoundException(nameof(Account), accId);

		await RequireNoDuplicateHolidayAsync(request.HolidayDate, request.Location, request.AccountId, excludeHolidayId: null, ct);

		var holiday = new Holiday
		{
			HolidayDate = request.HolidayDate,
			Name = request.Name,
			Location = request.Location,
			AccountId = request.AccountId,
			SourceSystem = "Manual",
			SyncedAt = DateTime.UtcNow,
		};

		await repository.AddHolidayAsync(holiday, ct);
		await repository.SaveChangesAsync(ct);
		return ToDto(holiday);
	}

	public async Task<HolidayDto> UpdateHolidayAsync(int holidayId, UpdateHolidayRequest request, CancellationToken ct = default)
	{
		var holiday = await repository.GetHolidayByIdAsync(holidayId, ct)
			?? throw new EntityNotFoundException(nameof(Holiday), holidayId);

		var newDate = request.HolidayDate ?? holiday.HolidayDate;
		var newLocation = request.Location ?? holiday.Location;
		var newAccountId = request.ClearAccountId ? null : request.AccountId ?? holiday.AccountId;

		if (request.AccountId is int accId)
			_ = await repository.GetAccountByIdAsync(accId, ct) ?? throw new EntityNotFoundException(nameof(Account), accId);

		await RequireNoDuplicateHolidayAsync(newDate, newLocation, newAccountId, excludeHolidayId: holidayId, ct);

		holiday.HolidayDate = newDate;
		if (request.Name is not null) holiday.Name = request.Name;
		holiday.Location = newLocation;
		holiday.AccountId = newAccountId;
		holiday.SourceSystem = "Manual"; // no longer purely KEKA-sourced once hand-edited
		holiday.SyncedAt = DateTime.UtcNow;

		await repository.SaveChangesAsync(ct);
		return ToDto(holiday);
	}

	/// <summary>Mirrors the DB's unique (HolidayDate, Location, AccountId)
	/// index (see HolidayConfiguration) as a friendly pre-check, so a real
	/// collision surfaces as a clear 400 instead of a raw SQL error. A
	/// company-wide holiday (AccountId null) and any number of client-specific
	/// ones are allowed to coexist on the same date/location - only an exact
	/// (date, location, client) repeat - including two company-wide entries -
	/// is rejected, same as the index enforces.</summary>
	private async Task RequireNoDuplicateHolidayAsync(DateOnly date, string location, int? accountId, int? excludeHolidayId, CancellationToken ct)
	{
		var sameDay = await repository.GetHolidaysAsync(from: date, to: date, ct: ct);
		var clash = sameDay.Any(h =>
			h.HolidayId != excludeHolidayId
			&& h.AccountId == accountId
			&& string.Equals(h.Location, location, StringComparison.OrdinalIgnoreCase));

		if (clash)
		{
			var scope = accountId is int ? "this client" : "all clients";
			throw new BusinessRuleException($"A holiday already exists for {location} on {date:yyyy-MM-dd} scoped to {scope}.");
		}
	}

	public async Task DeleteHolidayAsync(int holidayId, CancellationToken ct = default)
	{
		var holiday = await repository.GetHolidayByIdAsync(holidayId, ct)
			?? throw new EntityNotFoundException(nameof(Holiday), holidayId);
		repository.RemoveHoliday(holiday);
		await repository.SaveChangesAsync(ct);
	}

	// ---- REMOVE (Nov 2026): department / client / project ----
	// Each can only be removed when nothing uses it. Otherwise the message
	// lists what still does, so the admin knows what to move first.

	public async Task DeleteDepartmentAsync(int departmentId, CancellationToken ct = default)
	{
		var department = await repository.GetDepartmentByIdAsync(departmentId, ct)
			?? throw new EntityNotFoundException(nameof(Department), departmentId);

		var inUse = UsageList(
			(await repository.CountEmployeesInDepartmentAsync(departmentId, ct), "employee"),
			(await repository.CountAccountsInDepartmentAsync(departmentId, ct), "customer / internal account"),
			(await repository.CountChildDepartmentsAsync(departmentId, ct), "sub-department"));
		if (inUse is not null)
			throw new BusinessRuleException(
				$"{department.Name} can't be removed - {inUse} still use it. Remove them or move them to another department first.");

		repository.RemoveDepartment(department);
		await repository.SaveChangesAsync(ct);
	}

	public async Task DeleteAccountAsync(int accountId, CancellationToken ct = default)
	{
		var account = await repository.GetAccountByIdAsync(accountId, ct)
			?? throw new EntityNotFoundException(nameof(Account), accountId);

		var inUse = UsageList(
			(await repository.CountProjectsForAccountAsync(accountId, ct), "project"),
			(await repository.CountEmployeesWithPrimaryAccountAsync(accountId, ct), "employee (primary client)"),
			(await repository.CountHolidaysForAccountAsync(accountId, ct), "holiday"),
			(await repository.CountWeekOffsForAccountAsync(accountId, ct), "custom week off entry"));
		if (inUse is not null)
			throw new BusinessRuleException(
				$"{account.Name} can't be removed - {inUse} still use it. Remove them or move them to another client first.");

		repository.RemoveAccount(account);
		await repository.SaveChangesAsync(ct);
	}

	public async Task DeleteProjectAsync(int projectId, CancellationToken ct = default)
	{
		var project = await repository.GetProjectByIdAsync(projectId, ct)
			?? throw new EntityNotFoundException(nameof(Project), projectId);

		var lines = await repository.CountTimeEntriesForProjectAsync(projectId, ct);
		if (lines > 0)
			throw new BusinessRuleException(
				$"{project.Name} can't be removed - it has {lines} timesheet line(s). Mark it inactive instead, so its history is kept.");

		var inUse = UsageList(
			(await repository.CountUserStoriesForProjectAsync(projectId, ct), "user story"),
			(await repository.CountAllocationsForProjectAsync(projectId, ct), "allocated employee"));
		if (inUse is not null)
			throw new BusinessRuleException(
				$"{project.Name} can't be removed - {inUse} still use it. Remove them first.");

		// The project's own modules and task types go with it (none of them can
		// have timesheet lines - checked above). Task -> Module is ON DELETE
		// RESTRICT, so tasks first, then modules, then the project.
		var modules = await repository.GetModulesAsync(projectId, ct);
		foreach (var module in modules)
		{
			var tasks = await repository.GetTasksAsync(module.ModuleId, ct);
			foreach (var task in tasks)
			{
				var trackedTask = await repository.GetTaskByIdAsync(task.TaskId, ct);
				if (trackedTask is not null) repository.RemoveTask(trackedTask);
			}
			var trackedModule = await repository.GetModuleByIdAsync(module.ModuleId, ct);
			if (trackedModule is not null) repository.RemoveModule(trackedModule);
		}
		repository.RemoveProject(project);
		await repository.SaveChangesAsync(ct);
	}

	/// <summary>[(4, "employee"), (0, "account")] -> "4 employees"; null when all are 0.</summary>
	private static string? UsageList(params (int Count, string Name)[] items)
	{
		var parts = items
			.Where(i => i.Count > 0)
			.Select(i => i.Count == 1 ? $"1 {i.Name}" : $"{i.Count} {Plural(i.Name)}")
			.ToList();
		return parts.Count == 0 ? null : string.Join(" and ", parts);
	}

	private static string Plural(string name) => name switch
	{
		"employee (primary client)" => "employees (primary client)",
		"user story" => "user stories",
		_ => name + "s",
	};

	// ---- Project-wise resource allocation (admin reporting) ----

	public async Task<IReadOnlyList<ProjectResourceAllocationDto>> GetProjectResourceAllocationsAsync(CancellationToken ct = default)
	{
		var projects = await repository.GetProjectsWithAllocationsAsync(ct);
		return projects
			.Select(p => new ProjectResourceAllocationDto(p.ProjectId, p.Code, p.Name, p.EmployeeAllocations.Count))
			.OrderByDescending(r => r.ResourceCount)
			.ToList();
	}

	public async Task<IReadOnlyList<AllocatedEmployeeDto>> GetAllocatedEmployeesAsync(int projectId, CancellationToken ct = default)
	{
		var project = await repository.GetProjectWithAllocationsByIdAsync(projectId, ct)
			?? throw new EntityNotFoundException(nameof(Project), projectId);

		return project.EmployeeAllocations
			.Where(a => a.Employee is not null)
			.Select(a => new AllocatedEmployeeDto(a.Employee!.EmployeeId, a.Employee.EmployeeCode, a.Employee.FullName, a.Employee.Department?.Name ?? "—"))
			.OrderBy(e => e.FullName)
			.ToList();
	}

	// ---- Shared helpers ----

	/// <summary>Adds whichever of the Project Type's template Modules/Tasks
	/// the Project is still missing, matched by name (case-insensitive) -
	/// never renames, removes, or otherwise touches anything that already
	/// exists. For a brand-new Project (zero existing Modules) this is
	/// equivalent to generating the whole tree from scratch; for an
	/// already-populated Project it's a safe top-up.</summary>
	private async Task MergeModulesFromTemplateAsync(Project project, ProjectType projectType, CancellationToken ct)
	{
		var existingModules = await repository.GetModulesAsync(project.ProjectId, ct);
		foreach (var moduleTemplate in projectType.ModuleTemplates.OrderBy(m => m.SortOrder))
		{
			var existingModule = existingModules.FirstOrDefault(m => string.Equals(m.Name, moduleTemplate.Name, StringComparison.OrdinalIgnoreCase));
			int moduleId;
			if (existingModule is null)
			{
				var newModule = new Module { ProjectId = project.ProjectId, ProjectTypeId = projectType.ProjectTypeId, Name = moduleTemplate.Name, CreatedAt = DateTime.UtcNow };
				await repository.AddModuleAsync(newModule, ct);
				await repository.SaveChangesAsync(ct); // populates newModule.ModuleId before a task can reference it
				moduleId = newModule.ModuleId;
			}
			else
			{
				moduleId = existingModule.ModuleId;
			}

			var existingTasks = await repository.GetTasksAsync(moduleId, ct);
			foreach (var taskTemplate in moduleTemplate.TaskTemplates.OrderBy(t => t.SortOrder))
			{
				if (existingTasks.Any(t => string.Equals(t.Name, taskTemplate.Name, StringComparison.OrdinalIgnoreCase))) continue;
				await repository.AddTaskAsync(new WorkTask { ModuleId = moduleId, Name = taskTemplate.Name, CreatedAt = DateTime.UtcNow }, ct);
			}
		}
	}

	private async Task<Account> GetOrCreatePendingClassificationAccountAsync(CancellationToken ct)
	{
		var existing = await repository.GetAccountByNameAsync(PendingClassificationAccountName, ct);
		if (existing is not null) return existing;

		// Any Department works as a home for this account - it's an
		// administrative bucket, not tied to a real department. Pick the
		// lowest DepartmentId deterministically so this is stable across calls.
		var departments = await repository.GetDepartmentsAsync(ct);
		var department = departments.OrderBy(d => d.DepartmentId).FirstOrDefault()
			?? throw new BusinessRuleException("Cannot create the \"Pending Classification\" account - no departments exist yet.");

		var account = new Account
		{
			Name = PendingClassificationAccountName,
			DepartmentId = department.DepartmentId,
			AccountType = AccountType.Internal,
			CreatedAt = DateTime.UtcNow,
		};
		await repository.AddAccountAsync(account, ct);
		await repository.SaveChangesAsync(ct);
		return account;
	}

	/// <summary>Placeholder codes look like PEND-1, PEND-2, ... - admin
	/// replaces them with a real code once the project is properly classified.</summary>
	private async Task<string> GenerateNextPendingProjectCodeAsync(CancellationToken ct)
	{
		var projects = await repository.GetProjectsAsync(ct);
		var maxSuffix = projects
			.Select(p => p.Code)
			.Where(c => c.StartsWith("PEND-", StringComparison.OrdinalIgnoreCase))
			.Select(c => int.TryParse(c.AsSpan(5), out var n) ? n : 0)
			.DefaultIfEmpty(0)
			.Max();
		return $"PEND-{maxSuffix + 1}";
	}

	private async Task RequireDepartmentExistsAsync(int departmentId, CancellationToken ct)
	{
		var departments = await repository.GetDepartmentsAsync(ct);
		if (!departments.Any(d => d.DepartmentId == departmentId))
			throw new EntityNotFoundException(nameof(Department), departmentId);
	}

	private static void RequireValidBillingType(string? billingType)
	{
		if (!string.IsNullOrWhiteSpace(billingType) && !AllowedBillingTypes.Contains(billingType, StringComparer.OrdinalIgnoreCase))
			throw new BusinessRuleException($"Billing type must be one of: {string.Join(", ", AllowedBillingTypes)} (got \"{billingType}\").");
	}

	/// <summary>Same vocabulary as TimeEntry.Classification (Billable /
	/// NonBillable / PartialBillable) - see BillingClassificationRules. This
	/// only sets what new task lines on the project default to; it never
	/// touches any line's own Classification once created.</summary>
	private static void RequireValidDefaultBillable(string defaultBillable)
	{
		if (!BillingClassificationRules.Classifications.Contains(defaultBillable, StringComparer.OrdinalIgnoreCase))
			throw new BusinessRuleException($"Default classification must be one of: {string.Join(", ", BillingClassificationRules.Classifications)} (got \"{defaultBillable}\").");
	}

	/// <summary>CLIENT WEEK OFF (Nov 2026): ["Sat", "Sun"] -> "Sat,Sun" (same
	/// rules as a custom week off: 1 to 3 days).</summary>
	private static string ReadAccountWeekOffDays(string[] values)
	{
		var days = WeekOffDays.TryParse(values)
			?? throw new BusinessRuleException("Week off days must be day names like Sat,Sun.");
		if (days.Count == 0)
			throw new BusinessRuleException("Pick at least one week off day.");
		if (days.Count > 3)
			throw new BusinessRuleException("At most 3 week off days can be set.");
		return WeekOffDays.Format(days);
	}

	private static AccountType ParseAccountType(string value) =>
		Enum.TryParse<AccountType>(value, out var parsed)
			? parsed
			: throw new BusinessRuleException($"Account type must be \"Customer\" or \"Internal\" (got \"{value}\").");

	private static ProjectTypeWithTemplateDto ToTemplateDto(ProjectType t) => new(
		t.ProjectTypeId, t.Code, t.Name,
		t.ModuleTemplates.OrderBy(m => m.SortOrder).Select(m => new ProjectTypeModuleTemplateDto(
			m.ProjectTypeModuleTemplateId, m.Name, m.SortOrder,
			m.TaskTemplates.OrderBy(x => x.SortOrder).Select(x => new ProjectTypeTaskTemplateDto(x.ProjectTypeTaskTemplateId, x.Name, x.SortOrder)).ToList()
		)).ToList());

	private static AccountDto ToDto(Account a) => new(a.AccountId, a.DepartmentId, a.Name, a.AccountType.ToString(),
		WeekOffDays.ToShortNames(WeekOffDays.Parse(a.WeekOffDays)));

	private static void CheckProjectDates(DateOnly? startDate, DateOnly? endDate)
	{
		if (startDate is DateOnly start && endDate is DateOnly end && end < start)
			throw new BusinessRuleException("The project's end date can't be before its start date.");
	}

	/// <summary>PROJECT STAGE (Dec 2026): the stage must exist and belong to
	/// the project's own type.</summary>
	private async Task RequireStageOfTypeAsync(int stageId, int? projectTypeId, CancellationToken ct)
	{
		var stage = await repository.GetProjectTypeStageByIdAsync(stageId, ct)
			?? throw new EntityNotFoundException(nameof(ProjectTypeStage), stageId);
		if (projectTypeId is null)
			throw new BusinessRuleException("Pick the project type before its stage.");
		if (stage.ProjectTypeId != projectTypeId)
			throw new BusinessRuleException($"Stage \"{stage.Name}\" isn't one of this project type's stages.");
	}

	private static ProjectDto ToDto(Project p) => new(
		p.ProjectId, p.AccountId, p.Code, p.Name, p.DefaultBillable, p.IsActive,
		p.ProjectTypeId, p.ProjectType?.Name, p.ProjectTech, p.BillingType,
		p.CustomerPO, p.Notes, p.NeedsReview,
		p.ProjectLeadEmployeeId, p.ProjectLeadEmployee?.FullName,
		p.ProjectManagerEmployeeId, p.ProjectManagerEmployee?.FullName,
		p.DeliveryHeadEmployeeId, p.DeliveryHeadEmployee?.FullName,
		p.StartDate, p.EndDate,
		p.ProjectStageId, p.ProjectStage?.Name);

	private static ModuleDto ToDto(Module m) => new(m.ModuleId, m.ProjectId, m.Name, m.ProjectTypeId, m.ProjectType?.Code);
	private static WorkTaskDto ToDto(WorkTask t) => new(t.TaskId, t.ModuleId, t.Name);
	private static HolidayDto ToDto(Holiday h) => new(h.HolidayId, h.HolidayDate, h.Name, h.Location, h.AccountId);
}
