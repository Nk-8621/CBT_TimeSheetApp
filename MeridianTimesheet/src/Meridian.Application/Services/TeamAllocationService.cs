using System.Globalization;
using System.Net;
using Meridian.Application.Common;
using Meridian.Application.DTOs;
using Meridian.Application.Exceptions;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Entities;
using Meridian.Domain.Enums;

namespace Meridian.Application.Services;

/// <summary>
/// LEAD BILLING-TYPE CHANGE (Dec 2026): Team Compliance > Projects. Lets an admin
/// (any employee) or a listed Level 1 lead (own direct reports only, see
/// Common/AllocationEditAccess.cs) change the billing type of an employee's
/// EXISTING project allocations. Adding / removing projects stays admin-only in
/// Master Data. Every change is logged (Carbynetech_AllocationChangeLog) and, when
/// a lead made it, the people in Common/AllocationChangeRecipients get an email
/// and an in-app notification. Timesheet lines pick up the new type when they are
/// next added or edited; submitted / approved weeks don't change.
/// </summary>
public class TeamAllocationService(
	IEmployeeRepository employeeRepository,
	IMasterDataRepository masterDataRepository,
	IAllocationChangeRepository changeRepository,
	IEmailSender emailSender,
	TimesheetReminderSettings settings) : ITeamAllocationService
{
	private const int HistoryCount = 10;

	private static readonly Dictionary<string, string> Label = new()
	{
		["Billable"] = "Billable",
		["PartialBillable"] = "Partial billable",
		["NonBillable"] = "Non-billable",
	};

	private static string TypeText(string classification, string? category) =>
		(Label.TryGetValue(classification, out var l) ? l : classification) + (string.IsNullOrWhiteSpace(category) ? "" : $" · {category}");

	public async Task<TeamAllocationAccessDto> GetAccessAsync(string callerCode, bool callerIsAdmin, CancellationToken ct = default)
	{
		if (callerIsAdmin) return new TeamAllocationAccessDto(true, true);
		return new TeamAllocationAccessDto(AllocationEditAccess.IsLeadAllowed(callerCode), false);
	}

	/// <summary>Throws UnauthorizedAccessException when the caller may not edit this employee.</summary>
	private async Task<(Employee Caller, Employee Target)> CheckAsync(string callerCode, bool callerIsAdmin, string employeeCode, CancellationToken ct)
	{
		var caller = await employeeRepository.GetByCodeAsync(callerCode, ct)
			?? throw new EntityNotFoundException(nameof(Employee), callerCode);
		var target = await employeeRepository.GetByCodeAsync(employeeCode, ct)
			?? throw new EntityNotFoundException(nameof(Employee), employeeCode);
		if (callerIsAdmin) return (caller, target);
		if (!AllocationEditAccess.IsLeadAllowed(callerCode) || target.ManagerEmployeeId != caller.EmployeeId)
			throw new UnauthorizedAccessException("You can only change billing types for your own team.");
		return (caller, target);
	}

	public async Task<TeamAllocationsDto> GetAsync(string callerCode, bool callerIsAdmin, string employeeCode, CancellationToken ct = default)
	{
		var (_, target) = await CheckAsync(callerCode, callerIsAdmin, employeeCode, ct);
		var accountNames = (await masterDataRepository.GetAccountsAsync(ct)).ToDictionary(a => a.AccountId, a => a.Name);
		var deptName = (await masterDataRepository.GetDepartmentByIdAsync(target.DepartmentId, ct))?.Name ?? "—";

		var allocations = (await employeeRepository.GetProjectAllocationsAsync(target.EmployeeId, ct))
			.Where(a => a.Project is not null)
			.Select(a => new TeamAllocationDto(a.ProjectId, a.Project!.Code, a.Project.Name,
				accountNames.TryGetValue(a.Project.AccountId, out var n) ? n : "—", a.Classification, a.BillingCategory))
			.OrderBy(a => a.ProjectName)
			.ToList();

		var history = (await changeRepository.GetForEmployeeAsync(target.EmployeeId, HistoryCount, ct))
			.Select(l => new TeamAllocationChangeDto(l.Project?.Name ?? "—", l.OldClassification, l.OldBillingCategory,
				l.NewClassification, l.NewBillingCategory, l.ChangedBy?.FullName ?? "—", l.ChangedAt, l.Reason))
			.ToList();

		return new TeamAllocationsDto(target.EmployeeCode, target.FullName, deptName, allocations, history);
	}

	public async Task<int> UpdateAsync(string callerCode, bool callerIsAdmin, string employeeCode, TeamAllocationUpdateRequestDto request, CancellationToken ct = default)
	{
		var (caller, target) = await CheckAsync(callerCode, callerIsAdmin, employeeCode, ct);
		var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
		if (reason is { Length: > 500 }) throw new BusinessRuleException("The reason can be at most 500 characters.");

		// Tracked rows - changing them here is saved by changeRepository.SaveChangesAsync (same DbContext).
		var allocations = await employeeRepository.GetProjectAllocationsAsync(target.EmployeeId, ct);
		var now = DateTime.UtcNow;
		var changed = new List<(string Project, string Old, string New)>();

		foreach (var item in request.Changes ?? [])
		{
			var allocation = allocations.FirstOrDefault(a => a.ProjectId == item.ProjectId)
				?? throw new BusinessRuleException("Only the billing type of an existing project allocation can be changed. Adding projects is done by an admin.");
			var category = string.IsNullOrWhiteSpace(item.BillingCategory) ? null : item.BillingCategory.Trim();
			BillingClassificationRules.Validate(item.Classification, category);
			// OH is optional for Non-billable (Dec 2026); Billable still needs AMS / T&M / FB.
			if (item.Classification == "Billable" && category is null)
				throw new BusinessRuleException($"Pick a billing category for {allocation.Project?.Name ?? "the project"}.");
			if (allocation.Classification == item.Classification && allocation.BillingCategory == category) continue;

			await changeRepository.AddLogAsync(new AllocationChangeLog
			{
				EmployeeId = target.EmployeeId,
				ProjectId = allocation.ProjectId,
				OldClassification = allocation.Classification,
				OldBillingCategory = allocation.BillingCategory,
				NewClassification = item.Classification,
				NewBillingCategory = category,
				ChangedByEmployeeId = caller.EmployeeId,
				ChangedAt = now,
				Reason = reason,
			}, ct);
			changed.Add((allocation.Project?.Name ?? $"Project {allocation.ProjectId}",
				TypeText(allocation.Classification, allocation.BillingCategory), TypeText(item.Classification, category)));
			allocation.Classification = item.Classification;
			allocation.BillingCategory = category;
		}

		if (changed.Count == 0) return 0;

		// Changes made by a lead are reported to the admins in the recipients list.
		var recipients = new List<Employee>();
		if (!callerIsAdmin)
		{
			foreach (var code in AllocationChangeRecipients.EmployeeCodes.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				var r = await employeeRepository.GetByCodeAsync(code, ct);
				if (r is null || !r.IsActive || r.EmployeeId == caller.EmployeeId) continue;
				recipients.Add(r);
				var summary = string.Join("; ", changed.Select(c => $"{c.Project}: {c.Old} → {c.New}"));
				var message = $"{target.FullName} ({target.EmployeeCode}) - {summary}. Changed by {caller.FullName}{(reason is null ? "" : $". Reason: {reason}")}";
				await changeRepository.AddNotificationAsync(new Notification
				{
					EmployeeId = r.EmployeeId,
					Title = "Billing type changed",
					Message = message.Length > 500 ? message[..497] + "..." : message,
					NotificationKind = NotificationKind.Info,
					CreatedAt = now,
				}, ct);
			}
		}

		await changeRepository.SaveChangesAsync(ct);

		// Email after saving; a mail failure never undoes the change.
		if (emailSender.IsConfigured)
		{
			var when = now.AddMinutes(330).ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture); // India time
			foreach (var r in recipients.Where(r => !string.IsNullOrWhiteSpace(r.Email)))
			{
				try
				{
					var (html, text) = BuildEmail(r.FullName, target, caller.FullName, when, changed, reason);
					await emailSender.SendAsync(r.Email!.Trim(), r.FullName, $"Timesheet - Billing type changed - {target.FullName} ({target.EmployeeCode})", html, text, ct);
				}
				catch (Exception ex) when (ex is not OperationCanceledException)
				{
					// The in-app notification is already saved; ignore mail errors here.
				}
			}
		}

		return changed.Count;
	}

	private (string Html, string Text) BuildEmail(string recipientName, Employee target, string changedBy, string when,
		List<(string Project, string Old, string New)> changed, string? reason)
	{
		static string E(string s) => WebUtility.HtmlEncode(s);
		const string cell = "border:1px solid #e5e7eb;padding:5px 10px;text-align:left";
		var rows = string.Concat(changed.Select(c => $"<tr><td style=\"{cell}\">{E(c.Project)}</td><td style=\"{cell}\">{E(c.Old)}</td><td style=\"{cell}\"><b>{E(c.New)}</b></td></tr>"));
		var link = string.IsNullOrWhiteSpace(settings.AppUrl) ? "" : $"<p><a href=\"{E(settings.AppUrl)}\">Open the Timesheet Application</a></p>";
		var html = $"""
			<div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2933;line-height:1.5">
			  <p>Dear {E(recipientName)},</p>
			  <p>The billing type of <b>{E(target.FullName)} ({E(target.EmployeeCode)})</b> was changed by <b>{E(changedBy)}</b> on {E(when)}:</p>
			  <table style="border-collapse:collapse;font-size:13px;margin:4px 0 12px">
			    <tr><th style="{cell};background:#f3f4f6">Project</th><th style="{cell};background:#f3f4f6">Was</th><th style="{cell};background:#f3f4f6">Now</th></tr>
			    {rows}
			  </table>
			  {(reason is null ? "" : $"<p>Reason: {E(reason)}</p>")}
			  {link}
			  <p>Regards,<br/>Carbynetech India Pvt Ltd</p>
			  <p style="font-size:12px;color:#6b7280">This is an automated email. Please do not reply to this email.</p>
			</div>
			""";
		var list = string.Join(Environment.NewLine, changed.Select(c => $"  - {c.Project}: {c.Old} -> {c.New}"));
		var text = $"""
			Dear {recipientName},

			The billing type of {target.FullName} ({target.EmployeeCode}) was changed by {changedBy} on {when}:
			{list}
			{(reason is null ? "" : $"Reason: {reason}")}
			{(string.IsNullOrWhiteSpace(settings.AppUrl) ? "" : $"Open the Timesheet Application: {settings.AppUrl}")}

			Regards,
			Carbynetech India Pvt Ltd

			This is an automated email. Please do not reply to this email.
			""";
		return (html, text);
	}
}
