namespace Meridian.Application.Common;

/// <summary>
/// RESOURCE UTILISATION (Dec 2026): departments whose people count as Overhead (OH)
/// on Insights > Resource Utilisation - HR, Finance and the sales departments.
/// Matched on Carbynetech_Department.Code. Kept in code on purpose (like
/// NotifyExclusions.cs); add or remove a code and republish to change it.
/// </summary>
public static class OverheadDepartments
{
	public static readonly string[] Codes =
	[
		"HRD",
		"FINANCE",
		"SALES",
		"SALES-INDIANSALES",
		"SALES-MESALES",
	];

	public static bool Contains(string? departmentCode) =>
		!string.IsNullOrWhiteSpace(departmentCode)
		&& Codes.Any(c => string.Equals(c, departmentCode.Trim(), StringComparison.OrdinalIgnoreCase));
}
