namespace Meridian.Application.Interfaces.Services;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026): sends one email. The real
/// sender (SMTP) lives in Infrastructure and is configured under "Email" in
/// appsettings.json.</summary>
public interface IEmailSender
{
	/// <summary>False when sending is switched off or not configured.</summary>
	bool IsConfigured { get; }

	Task SendAsync(string toAddress, string toName, string subject, string htmlBody, string textBody, CancellationToken ct = default);
}
