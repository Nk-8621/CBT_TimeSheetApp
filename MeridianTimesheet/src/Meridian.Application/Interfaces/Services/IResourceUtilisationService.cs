using Meridian.Application.DTOs;

namespace Meridian.Application.Interfaces.Services;

/// <summary>RESOURCE UTILISATION (Dec 2026): month status per person for a year.</summary>
public interface IResourceUtilisationService
{
	Task<ResourceUtilisationReportDto> GetAsync(int year, CancellationToken ct = default);
}
