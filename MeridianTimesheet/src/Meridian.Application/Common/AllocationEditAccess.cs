namespace Meridian.Application.Common;

/// <summary>
/// LEAD BILLING-TYPE CHANGE (Dec 2026): who may change the billing type of an
/// employee's project allocation from Team Compliance > Projects.
///   Admins            - always, for any employee.
///   Leads in the list - only for their OWN direct reports (Level 1).
/// EMPTY list = every Level 1 lead (for their direct reports). Kept in code on
/// purpose (no employee codes in appsettings.json); edit and republish.
/// </summary>
public static class AllocationEditAccess
{
	public static readonly string[] LeadCodes =
	[
		"CBT1152",
	];

	/// <summary>True when this person may use the feature at all (admin, or a listed lead).</summary>
	public static bool IsLeadAllowed(string? employeeCode) =>
		LeadCodes.Length == 0
		|| (!string.IsNullOrWhiteSpace(employeeCode)
			&& LeadCodes.Any(c => string.Equals(c.Trim(), employeeCode.Trim(), StringComparison.OrdinalIgnoreCase)));
}

/// <summary>
/// LEAD BILLING-TYPE CHANGE (Dec 2026): who gets an email + in-app notification
/// when a LEAD changes a billing type (changes made by admins are not notified).
/// Kept in code on purpose; edit and republish.
/// </summary>
public static class AllocationChangeRecipients
{
	public static readonly string[] EmployeeCodes =
	[
		"CBT1128",
		"CBT1268",
	];
}
