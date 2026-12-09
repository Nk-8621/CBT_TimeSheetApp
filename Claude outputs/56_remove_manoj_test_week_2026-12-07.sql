-- 56: Remove test timesheet data for CBT1274, week 07-13 Dec 2026
--     (TimeEntry 4130, 4131 / WeekRecord 3034 and its approval history).
--     Backs up the rows first, then deletes inside one transaction.
--     Touches nothing else: only this employee and this week.

SET XACT_ABORT ON;

DECLARE @EmployeeId int = (SELECT EmployeeId FROM Carbynetech_Employee WHERE EmployeeCode = 'CBT1274');
DECLARE @Week date = '2026-12-07';

IF @EmployeeId IS NULL THROW 50001, 'Employee CBT1274 not found - nothing changed.', 1;

-- 1) Backup (new tables; fails safely if they already exist)
SELECT * INTO Carbynetech_Bkp56_TimeEntry
FROM Carbynetech_TimeEntry WHERE EmployeeId = @EmployeeId AND WeekStartDate = @Week;

SELECT * INTO Carbynetech_Bkp56_WeekRecord
FROM Carbynetech_WeekRecord WHERE EmployeeId = @EmployeeId AND WeekStartDate = @Week;

SELECT a.* INTO Carbynetech_Bkp56_ApprovalEvent
FROM Carbynetech_ApprovalEvent a
JOIN Carbynetech_WeekRecord w ON w.WeekRecordId = a.WeekRecordId
WHERE w.EmployeeId = @EmployeeId AND w.WeekStartDate = @Week;

-- Expected: 2 entries, 1 week record
IF (SELECT COUNT(*) FROM Carbynetech_Bkp56_TimeEntry) <> 2
   OR (SELECT COUNT(*) FROM Carbynetech_Bkp56_WeekRecord) <> 1
   THROW 50002, 'Row counts are not as expected (2 entries / 1 week). Nothing deleted - check the backup tables.', 1;

-- 2) Delete
BEGIN TRAN;

DELETE a FROM Carbynetech_ApprovalEvent a
JOIN Carbynetech_WeekRecord w ON w.WeekRecordId = a.WeekRecordId
WHERE w.EmployeeId = @EmployeeId AND w.WeekStartDate = @Week;

DELETE FROM Carbynetech_TimeEntry  WHERE EmployeeId = @EmployeeId AND WeekStartDate = @Week;
DELETE FROM Carbynetech_WeekRecord WHERE EmployeeId = @EmployeeId AND WeekStartDate = @Week;

COMMIT;

-- 3) Check: both should return 0 rows
SELECT * FROM Carbynetech_TimeEntry  WHERE EmployeeId = @EmployeeId AND WeekStartDate = @Week;
SELECT * FROM Carbynetech_WeekRecord WHERE EmployeeId = @EmployeeId AND WeekStartDate = @Week;

-- Undo (only if needed):
--   SET IDENTITY_INSERT Carbynetech_WeekRecord ON;   INSERT INTO Carbynetech_WeekRecord (<all columns>)   SELECT <all columns> FROM Carbynetech_Bkp56_WeekRecord;   SET IDENTITY_INSERT Carbynetech_WeekRecord OFF;
--   then the same for Carbynetech_TimeEntry and Carbynetech_ApprovalEvent.
-- When you're happy, drop the backups:
--   DROP TABLE Carbynetech_Bkp56_TimeEntry, Carbynetech_Bkp56_WeekRecord, Carbynetech_Bkp56_ApprovalEvent;
