namespace Meridian.Application.Common;

/// <summary>
/// TEST GROUP (Dec 2026): while testing, only these people get timesheet
/// emails (daily reminder and Notify). EMPTY = everyone gets them (normal use).
/// Kept in code on purpose (no employee codes in appsettings.json); empty the
/// list and republish to go live for everyone.
/// </summary>
public static class NotifyTestGroup
{
	public static readonly string[] EmployeeCodes =
	[
		// Empty = live for everyone (Dec 2026, HR testing Notify).
		// Earlier test group: CBT1268, CBT1267, CBT1230, CBT1274, CBT1263
	];

	/// <summary>True when the person may get an email: the list is empty, or they are on it.</summary>
	public static bool Allows(string employeeCode) =>
		EmployeeCodes.Length == 0
		|| EmployeeCodes.Any(c => string.Equals(c.Trim(), employeeCode, StringComparison.OrdinalIgnoreCase));
}
