/* =====================================================================
   55_add_client_location.sql  -  Carbynetech Timesheet
   CLIENT LOCATION (Dec 2026) - Master Data > Resources > Edit employee >
   "Works at client location"

   Adds ONE column to Carbynetech_Employee:
     IsAtClientLocation bit NOT NULL DEFAULT 0   (0 = normal, 1 = at client)
   Every existing employee gets 0, so nothing changes for anyone until an
   admin turns the switch on. Safe to run more than once.

   Run it on the database BEFORE deploying the backend that has this
   switch (the app reads this column for every employee).
   ===================================================================== */
SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.Carbynetech_Employee', N'IsAtClientLocation') IS NULL
BEGIN
    ALTER TABLE dbo.Carbynetech_Employee
        ADD IsAtClientLocation bit NOT NULL
            CONSTRAINT DF_Carbynetech_Employee_IsAtClientLocation DEFAULT (0);
    PRINT 'Added column Carbynetech_Employee.IsAtClientLocation (all employees = 0).';
END
ELSE
    PRINT 'Column Carbynetech_Employee.IsAtClientLocation already exists - nothing changed.';
GO

/* Check: should list nobody until the switch is turned on for someone. */
SELECT EmployeeCode, FullName, IsAtClientLocation
FROM dbo.Carbynetech_Employee
WHERE IsAtClientLocation = 1;
