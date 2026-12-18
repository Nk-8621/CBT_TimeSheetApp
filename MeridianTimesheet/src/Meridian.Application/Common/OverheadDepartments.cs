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

	/// <summary>CS (Dec 2026): Overhead too - but only while the person is not on a
	/// client (Customer account) project. On a client project they get the normal
	/// B / PB / NB / MX status from their allocations.</summary>
	public static readonly string[] UnlessOnClientProjectCodes =
	[
		"CS",
	];

	public static bool IsUnlessOnClientProject(string? departmentCode) =>
		!string.IsNullOrWhiteSpace(departmentCode)
		&& UnlessOnClientProjectCodes.Any(c => string.Equals(c, departmentCode.Trim(), StringComparison.OrdinalIgnoreCase));

	public static bool Contains(string? departmentCode) =>
		!string.IsNullOrWhiteSpace(departmentCode)
		&& Codes.Any(c => string.Equals(c, departmentCode.Trim(), StringComparison.OrdinalIgnoreCase));
}
