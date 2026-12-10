-- 58: Fill in the missing creation date (CreatedAt = 0001-01-01) for employees
--     added from Master Data. Used by Insights > Resource Utilisation.
--       CBT1351 (joined this week)  -> 2026-12-08
--       the other 12               -> 2026-11-15
--     Only rows that still have the empty date are changed. Backs up first.

SET XACT_ABORT ON;

-- 1) Backup
SELECT EmployeeId, EmployeeCode, CreatedAt
INTO Carbynetech_Bkp58_EmployeeCreatedAt
FROM Carbynetech_Employee
WHERE CreatedAt < '1900-01-01';

SELECT * FROM Carbynetech_Bkp58_EmployeeCreatedAt ORDER BY EmployeeCode;   -- expect 13 rows

-- 2) Update
BEGIN TRAN;

UPDATE Carbynetech_Employee
SET CreatedAt = '2026-12-08'
WHERE EmployeeCode = 'CBT1351' AND CreatedAt < '1900-01-01';

UPDATE Carbynetech_Employee
SET CreatedAt = '2026-11-15'
WHERE EmployeeCode IN ('CBT1331','CBT1349','CBT1350','CBT1335','CBT1309','CBT1315',
                       'CBT1316','CBT1322','CBT1330','CBT1340','CBT1341','CBT1345')
  AND CreatedAt < '1900-01-01';

COMMIT;

-- 3) Check: should return no rows
SELECT EmployeeCode, FullName, CreatedAt FROM Carbynetech_Employee WHERE CreatedAt < '1900-01-01';

-- Undo (only if needed):
--   UPDATE e SET e.CreatedAt = b.CreatedAt FROM Carbynetech_Employee e
--   JOIN Carbynetech_Bkp58_EmployeeCreatedAt b ON b.EmployeeId = e.EmployeeId;
-- When happy: DROP TABLE Carbynetech_Bkp58_EmployeeCreatedAt;
