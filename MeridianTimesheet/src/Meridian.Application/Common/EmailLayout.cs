/* COLOURED EMAIL LAYOUT (Dec 2026) - kept for later, switched off for now.
   To use it: remove this comment wrapper and use the commented "EmailLayout.Build"
   lines in TimesheetReminderService, NotStartedNotificationService and
   TimesheetStatusNotificationService.

using System.Net;

namespace Meridian.Application.Common;

/// <summary>
/// EMAIL DESIGN (Dec 2026): the coloured layout shared by all timesheet emails -
/// teal header and button, a coloured strip and highlighted box per reminder type,
/// grey footer. Tables and inline styles only, so Outlook (desktop / web / mobile)
/// shows it correctly.
/// </summary>
public static class EmailLayout
{
	private const string Teal = "#0f8a9c";
	private const string HeaderBg = "#b3e3e8";   // light teal header (Dec 2026)
	private const string HeaderInk = "#0b4f59";  // dark teal text on the light header

	/// <summary>Colours for the strip and the highlighted box of one reminder type.</summary>
	public record Accent(string Main, string Tint, string Border, string Ink);

	public static readonly Accent NotStarted = new("#d92d20", "#fef3f2", "#fecdca", "#912018");
	public static readonly Accent Draft = new("#f59e0b", "#fff7e6", "#fcd9a1", "#92400e");
	public static readonly Accent Approval = new("#6941c6", "#f4f0fd", "#d9cdf7", "#5b21b6");
	public static readonly Accent DailyReminder = new("#dc6803", "#fff6ed", "#fddcab", "#93370d");

	/// <param name="subtitle">Line under "Carbynetech Timesheet" in the header (plain text).</param>
	/// <param name="recipientName">Name after "Dear" (plain text).</param>
	/// <param name="boxLabel">Small label in the box, e.g. "Week" or "Date" (plain text).</param>
	/// <param name="boxValue">The week / date shown in the box (plain text).</param>
	/// <param name="badge">Coloured label under the date (plain text).</param>
	/// <param name="bodyHtml">The message paragraphs (already HTML).</param>
	/// <param name="appUrl">Link for the button; no button when empty.</param>
	public static string Build(string subtitle, Accent accent, string recipientName, string boxLabel, string boxValue, string badge, string bodyHtml, string? appUrl)
	{
		static string E(string s) => WebUtility.HtmlEncode(s);
		var button = string.IsNullOrWhiteSpace(appUrl)
			? ""
			: $"""<a href="{E(appUrl)}" style="display:inline-block;background:{Teal};color:#ffffff;text-decoration:none;font-weight:600;padding:10px 20px;border-radius:6px">Open the Timesheet Application</a>""";

		return $"""
			<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f4f6f8;font-family:Segoe UI,Arial,sans-serif">
			<tr><td align="center" style="padding:24px 12px">
			 <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="max-width:600px;width:100%;background:#ffffff;border:1px solid #e3e8ee;border-radius:10px;overflow:hidden">
			  <tr><td style="background:{HeaderBg};padding:18px 24px;color:{HeaderInk}">
			   <div style="font-size:18px;font-weight:700">Carbynetech Timesheet</div>
			   <div style="font-size:12px;color:#2c6b73">{E(subtitle)}</div>
			  </td></tr>
			  <tr><td style="height:4px;line-height:4px;font-size:0;background:{accent.Main}">&nbsp;</td></tr>
			  <tr><td style="padding:24px;font-size:14px;color:#1f2933;line-height:1.55">
			   <p style="margin:0 0 12px">Dear {E(recipientName)},</p>
			   <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{accent.Tint};border:1px solid {accent.Border};border-radius:8px;margin:0 0 14px">
			    <tr><td style="padding:12px 14px">
			     <div style="font-size:12px;color:{accent.Ink};font-weight:600;text-transform:uppercase;letter-spacing:.04em">{E(boxLabel)}</div>
			     <div style="font-size:15px;font-weight:700;color:#1f2933">{E(boxValue)}</div>
			     <div style="margin-top:6px"><span style="display:inline-block;background:{accent.Main};color:#ffffff;border-radius:999px;padding:2px 10px;font-size:12px;font-weight:700">{E(badge)}</span></div>
			    </td></tr>
			   </table>
			   {bodyHtml}
			   {button}
			   <p style="margin:22px 0 0">Regards,<br/>Carbynetech India Pvt Ltd</p>
			  </td></tr>
			  <tr><td style="background:#f8fafc;border-top:1px solid #e3e8ee;padding:12px 24px;font-size:11.5px;color:#6b7280">This is an automated email. Please do not reply to this email.</td></tr>
			 </table>
			</td></tr>
			</table>
			""";
	}

	/// <summary>A message paragraph in the layout's style.</summary>
	public static string P(string innerHtml) => $"""<p style="margin:0 0 16px">{innerHtml}</p>""";
}
*/
