using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using Meridian.Application.Interfaces.Services;
using Microsoft.Identity.Client;

namespace Meridian.Api.Email;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026): "Email" section of appsettings.json.
/// Mail is sent through Microsoft Graph as the app itself (OAuth 2.0 app-only),
/// signed in with a certificate - no mailbox password, MFA stays on. Tenant
/// and client ID are the app's own (the "AzureAd" section). IT grants the
/// Mail.Send application permission, restricted to the sender mailbox only.</summary>
public class EmailSettings
{
	/// <summary>Master switch. Off until IT has finished the setup.</summary>
	public bool Enabled { get; set; }

	/// <summary>The mailbox the mail is sent from.</summary>
	public string SenderAddress { get; set; } = "noreply@carbynetech.com";

	/// <summary>Certificate installed in the server's certificate store
	/// (Local Machine or Current User > Personal): its thumbprint.</summary>
	public string CertificateThumbprint { get; set; } = "";

	/// <summary>Or: a .pfx file on the server and its password (keep the
	/// password out of git - set it on the server only).</summary>
	public string CertificatePath { get; set; } = "";
	public string CertificatePassword { get; set; } = "";

	// Filled in from the "AzureAd" section at start-up.
	public string TenantId { get; set; } = "";
	public string ClientId { get; set; } = "";
}

public class GraphEmailSender(EmailSettings settings, IHttpClientFactory httpClientFactory, ILogger<GraphEmailSender> logger) : IEmailSender
{
	private static readonly string[] Scopes = ["https://graph.microsoft.com/.default"];
	private readonly Lazy<IConfidentialClientApplication> _app = new(() => BuildApp(settings));

	public bool IsConfigured =>
		settings.Enabled
		&& !string.IsNullOrWhiteSpace(settings.SenderAddress)
		&& !string.IsNullOrWhiteSpace(settings.TenantId)
		&& !string.IsNullOrWhiteSpace(settings.ClientId)
		&& (!string.IsNullOrWhiteSpace(settings.CertificateThumbprint) || !string.IsNullOrWhiteSpace(settings.CertificatePath));

	public Task SendAsync(string toAddress, string toName, string subject, string htmlBody, string textBody, CancellationToken ct = default) =>
		SendWithCcAsync(toAddress, toName, [], subject, htmlBody, textBody, ct);

	/// <summary>AUTO REMINDERS (Dec 2026): send with people in CC.</summary>
	public async Task SendWithCcAsync(string toAddress, string toName, IReadOnlyList<EmailRecipient> cc, string subject, string htmlBody, string textBody, CancellationToken ct = default)
	{
		if (!IsConfigured)
			throw new InvalidOperationException("Email sending is not configured (see the \"Email\" section of appsettings.json).");

		// MSAL caches the token and renews it when needed.
		var token = await _app.Value.AcquireTokenForClient(Scopes).ExecuteAsync(ct);

		var payload = new
		{
			message = new
			{
				subject,
				body = new { contentType = "HTML", content = htmlBody },
				toRecipients = new[] { new { emailAddress = new { address = toAddress, name = toName } } },
				ccRecipients = cc.Select(c => new { emailAddress = new { address = c.Address, name = c.Name } }).ToArray(),
			},
			saveToSentItems = false,
		};

		using var request = new HttpRequestMessage(HttpMethod.Post,
			$"https://graph.microsoft.com/v1.0/users/{Uri.EscapeDataString(settings.SenderAddress)}/sendMail")
		{
			Content = JsonContent.Create(payload),
		};
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

		var client = httpClientFactory.CreateClient("graph-mail");
		using var response = await client.SendAsync(request, ct);
		if (!response.IsSuccessStatusCode)
		{
			var detail = await response.Content.ReadAsStringAsync(ct);
			logger.LogWarning("Graph sendMail failed ({Status}): {Detail}", (int)response.StatusCode, detail);
			throw new InvalidOperationException($"Microsoft Graph refused the mail ({(int)response.StatusCode}).");
		}
	}

	private static IConfidentialClientApplication BuildApp(EmailSettings s) =>
		ConfidentialClientApplicationBuilder.Create(s.ClientId)
			.WithAuthority(AzureCloudInstance.AzurePublic, s.TenantId)
			.WithCertificate(LoadCertificate(s))
			.Build();

	private static X509Certificate2 LoadCertificate(EmailSettings s)
	{
		if (!string.IsNullOrWhiteSpace(s.CertificateThumbprint))
		{
			var thumb = s.CertificateThumbprint.Replace(" ", "").Trim();
			foreach (var location in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
			{
				using var store = new X509Store(StoreName.My, location);
				store.Open(OpenFlags.ReadOnly);
				var found = store.Certificates.Find(X509FindType.FindByThumbprint, thumb, validOnly: false);
				if (found.Count > 0) return found[0];
			}
			throw new InvalidOperationException($"Certificate with thumbprint {thumb} was not found in the server's certificate store.");
		}
		return new X509Certificate2(s.CertificatePath, s.CertificatePassword, X509KeyStorageFlags.MachineKeySet | X509KeyStorageFlags.EphemeralKeySet);
	}
}
