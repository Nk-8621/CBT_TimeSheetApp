using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>WELCOME EMAIL (Dec 2026): emails a newly added employee that their
/// Timesheet account is ready.</summary>
public interface IWelcomeEmailService
{
	/// <summary>Sends the welcome email. Never throws for a send problem; returns
	/// Sent, NoEmail, NotConfigured, NotInTestGroup or Failed.</summary>
	Task<string> SendAsync(EmployeeDto employee, CancellationToken ct = default);
}
