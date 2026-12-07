/* =====================================================================
   54_create_effective_hours.sql  -  Carbynetech Timesheet
   EFFECTIVE HOURS (Dec 2026) - Master Data > Effective Hours

   Creates TWO new tables for the Keka effective-hours upload:
     Carbynetech_EffectiveHoursUpload   - one row per uploaded file
     Carbynetech_EmployeeEffectiveHours - one row per employee per day
   No existing table or data is changed. Safe to run more than once.

   Run it on the database BEFORE deploying the backend that has the
   Effective Hours screen (the app reads these tables).
   ===================================================================== */
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.Carbynetech_EffectiveHoursUpload', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Carbynetech_EffectiveHoursUpload
    (
        EffectiveHoursUploadId int IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Carbynetech_EffectiveHoursUpload PRIMARY KEY,
        FileName             nvarchar(260) NOT NULL,
        FromDate             date          NOT NULL,   -- first date in the file
        ToDate               date          NOT NULL,   -- last date in the file
        [RowCount]           int           NOT NULL,
        UploadedByEmployeeId int           NOT NULL
            CONSTRAINT FK_Carbynetech_EffectiveHoursUpload_Employee
            REFERENCES dbo.Carbynetech_Employee (EmployeeId),
        UploadedAt           datetime2     NOT NULL    -- UTC
    );
    PRINT 'Created table Carbynetech_EffectiveHoursUpload.';
END
ELSE
    PRINT 'Table Carbynetech_EffectiveHoursUpload already exists - nothing changed.';

IF OBJECT_ID(N'dbo.Carbynetech_EmployeeEffectiveHours', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Carbynetech_EmployeeEffectiveHours
    (
        EmployeeEffectiveHoursId int IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Carbynetech_EmployeeEffectiveHours PRIMARY KEY,
        EmployeeId             int          NOT NULL
            CONSTRAINT FK_Carbynetech_EmployeeEffectiveHours_Employee
            REFERENCES dbo.Carbynetech_Employee (EmployeeId),
        WorkDate               date         NOT NULL,
        Hours                  decimal(5,2) NOT NULL,
        EffectiveHoursUploadId int          NOT NULL
            CONSTRAINT FK_Carbynetech_EmployeeEffectiveHours_Upload
            REFERENCES dbo.Carbynetech_EffectiveHoursUpload (EffectiveHoursUploadId)
    );

    CREATE UNIQUE INDEX IX_Carbynetech_EmployeeEffectiveHours_EmployeeId_WorkDate
        ON dbo.Carbynetech_EmployeeEffectiveHours (EmployeeId, WorkDate);

    PRINT 'Created table Carbynetech_EmployeeEffectiveHours.';
END
ELSE
    PRINT 'Table Carbynetech_EmployeeEffectiveHours already exists - nothing changed.';

/* Check */
SELECT
    (SELECT COUNT(*) FROM dbo.Carbynetech_EffectiveHoursUpload)   AS Uploads,
    (SELECT COUNT(*) FROM dbo.Carbynetech_EmployeeEffectiveHours) AS EffectiveHoursRows;
