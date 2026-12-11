using Meridian.Application.DTOs;
using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Meridian.Domain.Entities;

namespace Meridian.Application.Services;

/// <summary>LAST NOTIFIED (Dec 2026): records each email sent from a Notify button
/// on Team Compliance, and tells the screen when the week was last notified
/// (and to how many people) and when each person was last emailed.</summary>
public class NotifyLogService(INotifyLogRepository repository, IEmployeeRepository employeeRepository) : INotifyLogService
{
	public static readonly string[] Kinds = ["NotStarted", "Draft", "Level1"];

	public async Task RecordAsync(string kind, DateOnly weekStart, string? sentByCode, IReadOnlyList<string> recipientCodes, CancellationToken ct = default)
	{
		if (recipientCodes.Count == 0) return;
		var byCode = (await employeeRepository.GetAllAsync(ct)).ToDictionary(e => e.EmployeeCode, StringComparer.OrdinalIgnoreCase);
		int? sentBy = sentByCode is not null && byCode.TryGetValue(sentByCode, out var s) ? s.EmployeeId : null;
		var batch = Guid.NewGuid();
		var now = DateTime.UtcNow;
		var rows = recipientCodes
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Where(byCode.ContainsKey)
			.Select(c => new NotifyLog { BatchId = batch, Kind = kind, WeekStart = weekStart, EmployeeId = byCode[c].EmployeeId, SentByEmployeeId = sentBy, SentAt = now })
			.ToList();
		if (rows.Count == 0) return;
		await repository.AddRangeAsync(rows, ct);
		await repository.SaveChangesAsync(ct);
	}

	public async Task<LastNotifiedDto> GetAsync(string kind, DateOnly weekStart, CancellationToken ct = default)
	{
		var logs = await repository.GetForWeekAsync(kind, weekStart, ct);
		if (logs.Count == 0) return new LastNotifiedDto(null, 0, []);
		var last = logs[0];
		var lastCount = logs.Count(l => l.BatchId == last.BatchId);
		var people = logs
			.Where(l => l.Employee is not null)
			.GroupBy(l => l.Employee!.EmployeeCode)
			.Select(g => new LastNotifiedPersonDto(g.Key, g.Max(l => l.SentAt)))
			.ToList();
		return new LastNotifiedDto(last.SentAt, lastCount, people);
	}
}
