-- 60: Log of emails sent from the Notify buttons on Team Compliance
--     (Not Started / Draft / Level 1 approvers). Used to show "Last notified".
--     Only creates a new table; nothing existing is changed.

IF OBJECT_ID('dbo.Carbynetech_NotifyLog', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Carbynetech_NotifyLog
    (
        NotifyLogId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Carbynetech_NotifyLog PRIMARY KEY,
        BatchId          UNIQUEIDENTIFIER NOT NULL,
        Kind             NVARCHAR(20)     NOT NULL,   -- NotStarted, Draft, Level1
        WeekStart        DATE             NOT NULL,
        EmployeeId       INT              NOT NULL,   -- who got the email
        SentByEmployeeId INT              NULL,       -- who clicked Notify
        SentAt           DATETIME2        NOT NULL,
        CONSTRAINT FK_NotifyLog_Employee FOREIGN KEY (EmployeeId) REFERENCES dbo.Carbynetech_Employee (EmployeeId)
    );

    CREATE INDEX IX_NotifyLog_Kind_Week_SentAt ON dbo.Carbynetech_NotifyLog (Kind, WeekStart, SentAt);
END;

SELECT TOP 0 * FROM dbo.Carbynetech_NotifyLog;   -- check: shows the empty table's columns
