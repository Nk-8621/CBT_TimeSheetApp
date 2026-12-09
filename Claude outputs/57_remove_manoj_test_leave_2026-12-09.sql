-- 57: Remove the test leave for CBT1274 on Wed 09 Dec 2026.
--     A leave day can come from 3 places, so this checks all of them:
--       Carbynetech_DayTypeOverride (L / LH), Carbynetech_DayTypeRequest (leave / comp-off / unpaid),
--       Carbynetech_LeaveRecord. Backs up first, then deletes in one transaction.
--     Only this employee and this one date are touched.

SET XACT_ABORT ON;

DECLARE @EmployeeId int = (SELECT EmployeeId FROM Carbynetech_Employee WHERE EmployeeCode = 'CBT1274');
DECLARE @Day date = '2026-12-09';

IF @EmployeeId IS NULL THROW 50001, 'Employee CBT1274 not found - nothing changed.', 1;

-- 1) What was found (for your reference)
SELECT 'DayTypeOverride' AS Source, DayTypeOverrideId AS Id, EntryDate AS [Date], DayType AS [Type], NULL AS [Status]
  FROM Carbynetech_DayTypeOverride WHERE EmployeeId = @EmployeeId AND EntryDate = @Day AND DayType IN ('L','LH')
UNION ALL
SELECT 'DayTypeRequest', DayTypeRequestId, RequestDate, RequestType, Status
  FROM Carbynetech_DayTypeRequest WHERE EmployeeId = @EmployeeId AND RequestDate = @Day AND RequestType NOT IN ('WFH','OnDuty')
UNION ALL
SELECT 'LeaveRecord', LeaveRecordId, LeaveDate, LeaveType, Status
  FROM Carbynetech_LeaveRecord WHERE EmployeeId = @EmployeeId AND LeaveDate = @Day;

-- 2) Backup (new tables; fails safely if they already exist)
SELECT * INTO Carbynetech_Bkp57_DayTypeOverride FROM Carbynetech_DayTypeOverride
 WHERE EmployeeId = @EmployeeId AND EntryDate = @Day AND DayType IN ('L','LH');
SELECT * INTO Carbynetech_Bkp57_DayTypeRequest FROM Carbynetech_DayTypeRequest
 WHERE EmployeeId = @EmployeeId AND RequestDate = @Day AND RequestType NOT IN ('WFH','OnDuty');
SELECT * INTO Carbynetech_Bkp57_LeaveRecord FROM Carbynetech_LeaveRecord
 WHERE EmployeeId = @EmployeeId AND LeaveDate = @Day;

IF (SELECT COUNT(*) FROM Carbynetech_Bkp57_DayTypeOverride)
 + (SELECT COUNT(*) FROM Carbynetech_Bkp57_DayTypeRequest)
 + (SELECT COUNT(*) FROM Carbynetech_Bkp57_LeaveRecord) = 0
   THROW 50002, 'No leave found for CBT1274 on 2026-12-09 - nothing deleted.', 1;

-- 3) Delete
BEGIN TRAN;
DELETE FROM Carbynetech_DayTypeOverride WHERE EmployeeId = @EmployeeId AND EntryDate = @Day AND DayType IN ('L','LH');
DELETE FROM Carbynetech_DayTypeRequest  WHERE EmployeeId = @EmployeeId AND RequestDate = @Day AND RequestType NOT IN ('WFH','OnDuty');
DELETE FROM Carbynetech_LeaveRecord     WHERE EmployeeId = @EmployeeId AND LeaveDate = @Day;
COMMIT;

-- 4) Rows removed per table
SELECT 'DayTypeOverride' AS [Table], COUNT(*) AS Removed FROM Carbynetech_Bkp57_DayTypeOverride
UNION ALL SELECT 'DayTypeRequest', COUNT(*) FROM Carbynetech_Bkp57_DayTypeRequest
UNION ALL SELECT 'LeaveRecord',    COUNT(*) FROM Carbynetech_Bkp57_LeaveRecord;

-- When you're happy, drop the backups:
--   DROP TABLE Carbynetech_Bkp57_DayTypeOverride, Carbynetech_Bkp57_DayTypeRequest, Carbynetech_Bkp57_LeaveRecord;
