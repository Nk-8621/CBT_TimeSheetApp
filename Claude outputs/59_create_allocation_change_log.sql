-- 59: History of billing-type changes made from Team Compliance > Projects
--     (lead / admin changes the type of an employee's project allocation).
--     Only creates a new table; nothing existing is changed.

IF OBJECT_ID('dbo.Carbynetech_AllocationChangeLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Carbynetech_AllocationChangeLog
    (
        AllocationChangeLogId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Carbynetech_AllocationChangeLog PRIMARY KEY,
        EmployeeId            INT            NOT NULL,
        ProjectId             INT            NOT NULL,
        OldClassification     NVARCHAR(20)   NOT NULL,
        OldBillingCategory    NVARCHAR(10)   NULL,
        NewClassification     NVARCHAR(20)   NOT NULL,
        NewBillingCategory    NVARCHAR(10)   NULL,
        ChangedByEmployeeId   INT            NOT NULL,
        ChangedAt             DATETIME2      NOT NULL,
        Reason                NVARCHAR(500)  NULL,
        CONSTRAINT FK_AllocationChangeLog_Employee  FOREIGN KEY (EmployeeId)          REFERENCES dbo.Carbynetech_Employee (EmployeeId),
        CONSTRAINT FK_AllocationChangeLog_Project   FOREIGN KEY (ProjectId)           REFERENCES dbo.Carbynetech_Project (ProjectId),
        CONSTRAINT FK_AllocationChangeLog_ChangedBy FOREIGN KEY (ChangedByEmployeeId) REFERENCES dbo.Carbynetech_Employee (EmployeeId)
    );

    CREATE INDEX IX_AllocationChangeLog_Employee_ChangedAt
        ON dbo.Carbynetech_AllocationChangeLog (EmployeeId, ChangedAt);
END;

SELECT TOP 0 * FROM dbo.Carbynetech_AllocationChangeLog;   -- check: shows the empty table's columns
