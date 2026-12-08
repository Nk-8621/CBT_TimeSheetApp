namespace Meridian.Application.Common;

/// <summary>
/// NEVER NOTIFY (Dec 2026): people who never get a Not Started / timesheet
/// reminder email - left out of the daily reminder and the Notify list on
/// Team Compliance. Kept in code on purpose (no employee codes in
/// appsettings.json); add or remove a code here and republish.
/// </summary>
public static class NotifyExclusions
{
	public static readonly string[] EmployeeCodes =
	[
		"CBT1203", // Sandeep Mathur - General Manager, ME & India Region
		"CBT1000", // Srinivas Karri - Senior Vice President, Solution Engg
		"CBT1008", // Venkat Ravi Nanduri - Associate Vice President
	];

	public static bool Contains(string employeeCode) =>
		EmployeeCodes.Any(c => string.Equals(c.Trim(), employeeCode, StringComparison.OrdinalIgnoreCase));
}
