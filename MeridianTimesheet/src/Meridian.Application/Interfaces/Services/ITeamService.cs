using Meridian.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Meridian.Application.Interfaces.Services
{
	public interface ITeamService
	{
		/// <summary>This manager's direct reports only.</summary>
		Task<IReadOnlyList<TeamComplianceRowDto>> GetComplianceForManagerAsync(string managerEmployeeCode, DateOnly weekStart, CancellationToken ct = default);

		/// <summary>Every employee in the organization — callers must check
		/// Admin status themselves before calling this (enforced at the
		/// controller, same pattern as the rest of the API).</summary>
		Task<IReadOnlyList<TeamComplianceRowDto>> GetComplianceForAllAsync(DateOnly weekStart, CancellationToken ct = default);

		/// <summary>CLIENT LOCATION (Dec 2026): active people at a client location in the
		/// same scope as Team Compliance - this manager's direct reports, or everyone
		/// when managerEmployeeCode is null (admin). They are not part of Team Compliance.</summary>
		Task<int> GetClientLocationCountAsync(string? managerEmployeeCode, CancellationToken ct = default);
	}
}
