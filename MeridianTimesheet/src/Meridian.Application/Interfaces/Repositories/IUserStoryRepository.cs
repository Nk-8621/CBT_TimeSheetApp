using Meridian.Domain.Entities;

namespace Meridian.Application.Interfaces.Repositories;

public interface IUserStoryRepository
{
	/// <summary>All of one employee's user stories (newest first), with Project loaded.</summary>
	Task<IReadOnlyList<UserStory>> GetForEmployeeAsync(int employeeId, CancellationToken ct = default);
	Task<UserStory?> GetByIdAsync(int userStoryId, CancellationToken ct = default);
	/// <summary>REPORT TASK DETAILS (Dec 2026): story id -> story name, for these ids.</summary>
	Task<Dictionary<int, string>> GetNamesAsync(IReadOnlyCollection<int> userStoryIds, CancellationToken ct = default);
	Task AddAsync(UserStory userStory, CancellationToken ct = default);
	void Remove(UserStory userStory);

	/// <summary>Number of tasks (timesheet lines) per story, in any week, for one
	/// employee's stories. Stories with no tasks are not in the dictionary.</summary>
	Task<Dictionary<int, int>> GetTaskCountsAsync(int employeeId, CancellationToken ct = default);

	/// <summary>REMOVE FROM WEEK (Dec 2026): the weeks (Mondays) one story has tasks in, oldest first.</summary>
	Task<IReadOnlyList<DateOnly>> GetTaskWeeksAsync(int userStoryId, CancellationToken ct = default);

	// ---- PROJECT STORIES (Nov 2026): story names a manager adds for a project ----
	/// <summary>All story names (open and closed) of these projects, CreatedBy loaded.</summary>
	Task<IReadOnlyList<ProjectStoryName>> GetProjectStoryNamesAsync(IReadOnlyCollection<int> projectIds, CancellationToken ct = default);
	Task<ProjectStoryName?> GetProjectStoryNameByIdAsync(int projectStoryNameId, CancellationToken ct = default);
	Task AddProjectStoryNameAsync(ProjectStoryName storyName, CancellationToken ct = default);
	/// <summary>Number of different employees with a story made from each name.</summary>
	Task<Dictionary<int, int>> GetProjectStoryNameUsageAsync(IReadOnlyCollection<int> projectStoryNameIds, CancellationToken ct = default);

	Task SaveChangesAsync(CancellationToken ct = default);
}
