using Meridian.Domain.Entities;

namespace Meridian.Application.Interfaces.Repositories;

/// <summary>EFFECTIVE HOURS (Dec 2026).</summary>
public interface IEffectiveHoursRepository
{
	Task<IReadOnlyList<EmployeeEffectiveHours>> GetForRangeAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

	/// <summary>Uploads whose dates overlap from..to, newest first.</summary>
	Task<IReadOnlyList<EffectiveHoursUpload>> GetUploadsOverlappingAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

	/// <summary>The latest uploads, newest first (upload history).</summary>
	Task<IReadOnlyList<EffectiveHoursUpload>> GetRecentUploadsAsync(int take, CancellationToken ct = default);

	/// <summary>Saves the upload and its rows; rows already stored for the same
	/// employee and day are replaced.</summary>
	Task SaveUploadAsync(EffectiveHoursUpload upload, IReadOnlyList<EmployeeEffectiveHours> rows, CancellationToken ct = default);
}
