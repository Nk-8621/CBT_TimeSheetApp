namespace Meridian.Application.Interfaces.Services;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026): sends one email. The real
/// sender (SMTP) lives in Infrastructure and is configured under "Email" in
/// appsettings.json.</summary>
public interface IEmailSender
{
	/// <summary>False when sending is switched off or not configured.</summary>
	bool IsConfigured { get; }

	Task SendAsync(string toAddress, string toName, string subject, string htmlBody, string textBody, CancellationToken ct = default);

	/// <summary>AUTO REMINDERS (Dec 2026): the same, with people in CC.</summary>
	Task SendWithCcAsync(string toAddress, string toName, IReadOnlyList<EmailRecipient> cc, string subject, string htmlBody, string textBody, CancellationToken ct = default);
}

/// <summary>AUTO REMINDERS (Dec 2026): an email address and display name.</summary>
public record EmailRecipient(string Address, string Name);
