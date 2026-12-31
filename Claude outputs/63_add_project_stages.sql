/* =====================================================================
   63_add_project_stages.sql  -  Carbynetech Timesheet
   PROJECT STAGE (Dec 2026)

   What it does (nothing is deleted or changed in existing rows):
     1. New table Carbynetech_ProjectTypeStage - the stages HR gives for each
        project type (methodology): name, optional description, order.
     2. New optional column Carbynetech_Project.ProjectStageId - the
        project's current stage, set by admin. Empty for every existing project.
     3. New project type "SAP ASAP" (code PT_ASAP).
     4. HR's stages:  Agile Scrum (8) - Activate (6) - SAP ASAP (5)

   Safe to run again: anything that already exists is skipped.

   Run in ONE SSMS tab, top to bottom (F5). It stops before COMMIT:
     1. Preview   2. Backup   3. Change (inside BEGIN TRAN)   4. Check
     5. Then run COMMIT;  (or ROLLBACK; if the check looks wrong)
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/* ---- 1. Preview ---- */
SELECT ProjectTypeId, Code, Name FROM dbo.Carbynetech_ProjectType
WHERE Code IN (N'PT_AGILE_SCRUM', N'PT_ACTIVATE', N'PT_ASAP');          -- PT_ASAP missing = will be created
SELECT OBJECT_ID(N'dbo.Carbynetech_ProjectTypeStage') AS StageTableId,    -- NULL = will be created
       COL_LENGTH(N'dbo.Carbynetech_Project', N'ProjectStageId') AS ProjectStageColumn;  -- NULL = will be added
GO

/* ---- 2. Backup (project rows and project types, as they are now) ---- */
IF OBJECT_ID(N'dbo.Carbynetech_Project_Backup_20261231') IS NULL
    SELECT * INTO dbo.Carbynetech_Project_Backup_20261231 FROM dbo.Carbynetech_Project;
IF OBJECT_ID(N'dbo.Carbynetech_ProjectType_Backup_20261231') IS NULL
    SELECT * INTO dbo.Carbynetech_ProjectType_Backup_20261231 FROM dbo.Carbynetech_ProjectType;
GO

/* ---- 3. Change ---- */
BEGIN TRAN;
GO

IF OBJECT_ID(N'dbo.Carbynetech_ProjectTypeStage') IS NULL
BEGIN
    CREATE TABLE dbo.Carbynetech_ProjectTypeStage
    (
        ProjectTypeStageId int IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Carbynetech_ProjectTypeStage PRIMARY KEY,
        ProjectTypeId int NOT NULL
            CONSTRAINT FK_Carbynetech_ProjectTypeStage_ProjectType
            REFERENCES dbo.Carbynetech_ProjectType (ProjectTypeId) ON DELETE CASCADE,
        Name nvarchar(150) NOT NULL,
        Description nvarchar(500) NULL,
        SortOrder int NOT NULL,
        CONSTRAINT UQ_Carbynetech_ProjectTypeStage_Type_Name UNIQUE (ProjectTypeId, Name)
    );
    PRINT 'Created table Carbynetech_ProjectTypeStage.';
END
GO

IF COL_LENGTH(N'dbo.Carbynetech_Project', N'ProjectStageId') IS NULL
BEGIN
    ALTER TABLE dbo.Carbynetech_Project ADD ProjectStageId int NULL;
    PRINT 'Added column Carbynetech_Project.ProjectStageId.';
END
GO

IF OBJECT_ID(N'dbo.FK_Carbynetech_Project_ProjectTypeStage') IS NULL
BEGIN
    ALTER TABLE dbo.Carbynetech_Project
        ADD CONSTRAINT FK_Carbynetech_Project_ProjectTypeStage
        FOREIGN KEY (ProjectStageId) REFERENCES dbo.Carbynetech_ProjectTypeStage (ProjectTypeStageId);
    PRINT 'Added the project stage link.';
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Carbynetech_ProjectType WHERE Code = N'PT_ASAP')
BEGIN
    INSERT INTO dbo.Carbynetech_ProjectType (Code, Name) VALUES (N'PT_ASAP', N'SAP ASAP');
    PRINT 'Created project type SAP ASAP (PT_ASAP).';
END
GO

/* HR's stages. A stage that already exists for its type is skipped. */
DECLARE @Stages TABLE (TypeCode nvarchar(20), SortOrder int, Name nvarchar(150), Description nvarchar(500));
INSERT INTO @Stages (TypeCode, SortOrder, Name, Description) VALUES
 (N'PT_AGILE_SCRUM', 1, N'Initiation',                  N'Charter, PO/SOW, team onboarding'),
 (N'PT_AGILE_SCRUM', 2, N'Discovery / Product Backlog', N'Requirements, user stories, prioritisation'),
 (N'PT_AGILE_SCRUM', 3, N'Sprint 0 / Planning',         N'Architecture, environments, release plan'),
 (N'PT_AGILE_SCRUM', 4, N'Sprint Execution',            N'Build, test, review, and retrospective in each sprint'),
 (N'PT_AGILE_SCRUM', 5, N'UAT / Release Readiness',     N'Business sign-off, regression testing'),
 (N'PT_AGILE_SCRUM', 6, N'Deployment / Go-Live',        NULL),
 (N'PT_AGILE_SCRUM', 7, N'Hypercare',                   N'Post-release support'),
 (N'PT_AGILE_SCRUM', 8, N'Closure',                     N'Handover, lessons learned'),
 (N'PT_ACTIVATE',    1, N'Discover', NULL),
 (N'PT_ACTIVATE',    2, N'Prepare',  NULL),
 (N'PT_ACTIVATE',    3, N'Explore',  NULL),
 (N'PT_ACTIVATE',    4, N'Realize',  NULL),
 (N'PT_ACTIVATE',    5, N'Deploy',   NULL),
 (N'PT_ACTIVATE',    6, N'Run',      NULL),
 (N'PT_ASAP',        1, N'Project Preparation', NULL),
 (N'PT_ASAP',        2, N'Business Blueprint',  NULL),
 (N'PT_ASAP',        3, N'Realization',         NULL),
 (N'PT_ASAP',        4, N'Final Preparation',   NULL),
 (N'PT_ASAP',        5, N'Go-Live',             NULL);

INSERT INTO dbo.Carbynetech_ProjectTypeStage (ProjectTypeId, Name, Description, SortOrder)
SELECT t.ProjectTypeId, s.Name, s.Description, s.SortOrder
FROM @Stages s
JOIN dbo.Carbynetech_ProjectType t ON t.Code = s.TypeCode
WHERE NOT EXISTS (SELECT 1 FROM dbo.Carbynetech_ProjectTypeStage x
                  WHERE x.ProjectTypeId = t.ProjectTypeId AND x.Name = s.Name);
PRINT CONCAT('Stages added: ', @@ROWCOUNT);

/* A type code that wasn't found would add no stages - list any here (expect none). */
SELECT DISTINCT s.TypeCode AS TypeCodeNotFound
FROM @Stages s
WHERE NOT EXISTS (SELECT 1 FROM dbo.Carbynetech_ProjectType t WHERE t.Code = s.TypeCode);
GO

/* ---- 4. Check ----
   Expect: Agile Scrum 8, Activate 6, SAP ASAP 5 stages, in order;
           every project's ProjectStageId is NULL (no project changed). */
SELECT t.Name AS ProjectType, s.SortOrder, s.Name AS Stage, s.Description
FROM dbo.Carbynetech_ProjectTypeStage s
JOIN dbo.Carbynetech_ProjectType t ON t.ProjectTypeId = s.ProjectTypeId
ORDER BY t.Name, s.SortOrder;

SELECT t.Name AS ProjectType, COUNT(*) AS Stages
FROM dbo.Carbynetech_ProjectTypeStage s
JOIN dbo.Carbynetech_ProjectType t ON t.ProjectTypeId = s.ProjectTypeId
GROUP BY t.Name ORDER BY t.Name;

SELECT COUNT(*) AS Projects, SUM(CASE WHEN ProjectStageId IS NULL THEN 1 ELSE 0 END) AS ProjectsWithNoStage
FROM dbo.Carbynetech_Project;          -- both numbers should be the same
GO

/* ---- 5. If the check looks right, run:   COMMIT;
          Otherwise run:                    ROLLBACK;            ---- */
-- COMMIT;
-- ROLLBACK;
