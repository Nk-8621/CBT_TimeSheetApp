/* =====================================================================
   52_create_timesheet_reminder_log.sql  -  Carbynetech Timesheet
   DAILY TIMESHEET REMINDER (Dec 2026)

   Creates ONE new table, Carbynetech_TimesheetReminderLog: one row per
   reminder email sent, so nobody gets the email twice for the same day.
   No existing table or data is changed. Safe to run more than once.

   Run it on the database BEFORE deploying the backend from branch
   Daily_Timesheet_Reminder_0112 (the app reads this table).
   ===================================================================== */
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.Carbynetech_TimesheetReminderLog', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Carbynetech_TimesheetReminderLog
    (
        TimesheetReminderLogId int IDENTITY(1,1) NOT NULL
            CONSTRAINT PK_Carbynetech_TimesheetReminderLog PRIMARY KEY,
        EmployeeId   int            NOT NULL
            CONSTRAINT FK_Carbynetech_TimesheetReminderLog_Employee
            REFERENCES dbo.Carbynetech_Employee (EmployeeId),
        ForDate      date           NOT NULL,   -- the day that had 0 hours
        SentToEmail  nvarchar(256)  NOT NULL,
        SentAt       datetime2      NOT NULL    -- UTC
    );

    CREATE UNIQUE INDEX IX_Carbynetech_TimesheetReminderLog_EmployeeId_ForDate
        ON dbo.Carbynetech_TimesheetReminderLog (EmployeeId, ForDate);

    PRINT 'Created table Carbynetech_TimesheetReminderLog.';
END
ELSE
    PRINT 'Table Carbynetech_TimesheetReminderLog already exists - nothing changed.';

/* Check */
SELECT COUNT(*) AS RowsInReminderLog FROM dbo.Carbynetech_TimesheetReminderLog;
