namespace Meridian.Application.DTOs;

/// <summary>LAST NOTIFIED (Dec 2026): the last Notify click for a week and kind, and
/// when each person was last emailed that week. LastSentAt is null when nobody
/// has been notified yet.</summary>
public record LastNotifiedDto(DateTime? LastSentAt, int LastCount, IReadOnlyList<LastNotifiedPersonDto> People);

public record LastNotifiedPersonDto(string EmployeeCode, DateTime LastSentAt);
