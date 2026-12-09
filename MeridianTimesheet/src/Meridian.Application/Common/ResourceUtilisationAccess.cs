namespace Meridian.Application.Common;

/// <summary>
/// RESOURCE UTILISATION (Dec 2026): who may open Insights > Resource Utilisation.
/// While this list has codes, ONLY these people see the screen (menu and API),
/// admin or not. EMPTY = every admin sees it. Kept in code on purpose (no
/// employee codes in appsettings.json); edit the list and republish to change it.
/// </summary>
public static class ResourceUtilisationAccess
{
	public static readonly string[] EmployeeCodes =
	[
		"CBT1268",
	];

	public static bool Allows(string? employeeCode, bool isAdmin) =>
		EmployeeCodes.Length == 0
			? isAdmin
			: !string.IsNullOrWhiteSpace(employeeCode)
				&& EmployeeCodes.Any(c => string.Equals(c.Trim(), employeeCode.Trim(), StringComparison.OrdinalIgnoreCase));
}
