namespace Meridian.Domain.Entities;

/// <summary>
/// PROJECT STAGE (Dec 2026): one stage of a ProjectType's methodology, as
/// given by HR (e.g. Agile Scrum: Initiation, Discovery / Product Backlog,
/// ...). A Project's current stage (Project.ProjectStageId) is picked from
/// its own type's stages. Separate from the old Module templates, which stay
/// as they are.
/// </summary>
public class ProjectTypeStage
{
    public int ProjectTypeStageId { get; set; }
    public int ProjectTypeId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public int SortOrder { get; set; }

    public ProjectType? ProjectType { get; set; }
}
