namespace Meridian.Application.Common;

/// <summary>
/// RESOURCE UTILISATION (Dec 2026): who may open Insights > Resource Utilisation
/// (menu and API) and see the "People by billing" strip on Team Compliance.
/// Every ADMIN may, plus anyone listed here (admin or not). Kept in code on
/// purpose (no employee codes in appsettings.json); edit and republish.
/// </summary>
public static class ResourceUtilisationAccess
{
	public static readonly string[] EmployeeCodes =
	[
		"CBT1268",
	];

	public static bool Allows(string? employeeCode, bool isAdmin) =>
		isAdmin
		|| (!string.IsNullOrWhiteSpace(employeeCode)
			&& EmployeeCodes.Any(c => string.Equals(c.Trim(), employeeCode.Trim(), StringComparison.OrdinalIgnoreCase)));
}
