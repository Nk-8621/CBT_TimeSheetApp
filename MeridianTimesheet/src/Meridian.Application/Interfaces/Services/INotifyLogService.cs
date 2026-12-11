using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>LAST NOTIFIED (Dec 2026). Kind: NotStarted, Draft or Level1.</summary>
public interface INotifyLogService
{
	Task RecordAsync(string kind, DateOnly weekStart, string? sentByCode, IReadOnlyList<string> recipientCodes, CancellationToken ct = default);
	Task<LastNotifiedDto> GetAsync(string kind, DateOnly weekStart, CancellationToken ct = default);
}
