/* =====================================================================
   61_add_employee_team_skills.sql  -  Carbynetech Timesheet
   TEAM AND SKILLS (Dec 2026) - Master Data > Resources > Add / Edit employee
   > "Team" and "Skills"

   Adds TWO optional columns to Carbynetech_Employee:
     Team    nvarchar(100) NULL   e.g. '.NET'
     Skills  nvarchar(500) NULL   comma-separated, e.g. '.NET, React, SQL'
   Every existing employee gets NULL (empty), so nothing changes for anyone
   until an admin fills them in. Safe to run more than once.

   Run it on the database BEFORE deploying the backend that has these fields
   (the app reads these columns for every employee - without them every
   screen that loads employees fails).

   Steps - run all of it in ONE SSMS tab:
     1. Preview   - shows whether the columns already exist
     2. Backup    - copies Carbynetech_Employee to a backup table (once)
     3. Change    - inside BEGIN TRAN
     4. Check     - both columns must show up
     5. COMMIT if the check is right, otherwise ROLLBACK
   ===================================================================== */
SET NOCOUNT ON;

/* ---- 1. Preview ---- */
SELECT name AS ColumnName, TYPE_NAME(system_type_id) AS DataType, max_length / 2 AS MaxChars, is_nullable
FROM sys.columns
WHERE object_id = OBJECT_ID(N'dbo.Carbynetech_Employee') AND name IN (N'Team', N'Skills');
-- Nothing listed = the columns don't exist yet (expected on the first run).

/* ---- 2. Backup (skipped if today's backup already exists) ---- */
IF OBJECT_ID(N'dbo.Carbynetech_Employee_Backup_20261228', N'U') IS NULL
BEGIN
    SELECT * INTO dbo.Carbynetech_Employee_Backup_20261228 FROM dbo.Carbynetech_Employee;
    PRINT 'Backup table dbo.Carbynetech_Employee_Backup_20261228 created.';
END
ELSE
    PRINT 'Backup table already exists - not copied again.';
GO

/* ---- 3. Change ---- */
BEGIN TRAN;

IF COL_LENGTH(N'dbo.Carbynetech_Employee', N'Team') IS NULL
BEGIN
    ALTER TABLE dbo.Carbynetech_Employee ADD Team nvarchar(100) NULL;
    PRINT 'Added column Carbynetech_Employee.Team (all employees empty).';
END
ELSE
    PRINT 'Column Carbynetech_Employee.Team already exists - nothing changed.';

IF COL_LENGTH(N'dbo.Carbynetech_Employee', N'Skills') IS NULL
BEGIN
    ALTER TABLE dbo.Carbynetech_Employee ADD Skills nvarchar(500) NULL;
    PRINT 'Added column Carbynetech_Employee.Skills (all employees empty).';
END
ELSE
    PRINT 'Column Carbynetech_Employee.Skills already exists - nothing changed.';

/* ---- 4. Check: both rows should show, nvarchar, 100 / 500, nullable = 1 ---- */
SELECT name AS ColumnName, TYPE_NAME(system_type_id) AS DataType, max_length / 2 AS MaxChars, is_nullable
FROM sys.columns
WHERE object_id = OBJECT_ID(N'dbo.Carbynetech_Employee') AND name IN (N'Team', N'Skills');

/* ---- 5. If the check shows both columns, run:   COMMIT;
          Otherwise run:                             ROLLBACK;            ---- */
-- COMMIT;
-- ROLLBACK;
