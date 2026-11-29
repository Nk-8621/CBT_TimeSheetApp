using Meridian.Application.Interfaces.Repositories;
using Meridian.Application.Interfaces.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;

namespace Meridian.Api.Auth;

/// <summary>
/// Resolves the calling employee from the current Entra access token's
/// claims. Fast path: the token's "oid" claim already matches an
/// Employee.EntraObjectId from a previous sign-in. First-ever sign-in for
/// an employee: no Employee row has that oid yet, so this falls back to
/// matching by email/UPN against an existing Employee record (created by
/// an admin via Master Data) and links that record's EntraObjectId to the
/// oid for next time (just-in-time linking, not employee creation - a
/// Microsoft account with no matching Employee record resolves to null
/// here, which the caller treats as "not a recognized employee").
/// Admin status is always checked against the database's
/// Carbynetech_EmployeeRole table, never trusted from claims, since Entra
/// App Roles aren't configured for this app.
/// </summary>
public class CurrentUserService : ICurrentUserService
{
    /// <summary>ACT AS (testing): header the frontend sends while an admin uses
    /// the app as another employee.</summary>
    public const string ActAsHeader = "X-Act-As-Employee";

    /// <summary>ACT AS (testing): appsettings switch. Off unless
    /// "Testing": { "ActAsEnabled": true } is set on the server.</summary>
    public const string ActAsSetting = "Testing:ActAsEnabled";

    private readonly Lazy<string?> _realEmployeeCode;
    private readonly Lazy<(string? Code, bool Acting)> _effective;
    private readonly Lazy<bool> _isAdmin;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor, IEmployeeRepository employeeRepository, IConfiguration configuration)
    {
        _realEmployeeCode = new Lazy<string?>(() => ResolveEmployeeCode(httpContextAccessor, employeeRepository));
        _effective = new Lazy<(string?, bool)>(() => ResolveEffective(httpContextAccessor, employeeRepository, configuration));
        _isAdmin = new Lazy<bool>(() => ResolveIsAdmin(employeeRepository, EmployeeCode));
    }

    /// <summary>Who the app acts for: the signed-in employee, or - while an admin
    /// is acting as someone - that employee, with exactly their own rights.</summary>
    public string? EmployeeCode => _effective.Value.Code;
    public bool IsAdmin => _isAdmin.Value;
    public string? RealEmployeeCode => _realEmployeeCode.Value;
    public bool IsActingAs => _effective.Value.Acting;

    /// <summary>True when the server allows Act as at all.</summary>
    public static bool IsActAsEnabled(IConfiguration configuration) =>
        configuration.GetValue<bool>(ActAsSetting);

    /// <summary>True when this signed-in (real) employee may act as others:
    /// the switch is on and they hold the ADMIN role.</summary>
    public bool CanActAs(IEmployeeRepository employeeRepository, IConfiguration configuration) =>
        IsActAsEnabled(configuration) && ResolveIsAdmin(employeeRepository, RealEmployeeCode);

    private (string? Code, bool Acting) ResolveEffective(IHttpContextAccessor accessor, IEmployeeRepository employeeRepository, IConfiguration configuration)
    {
        var real = RealEmployeeCode;
        var requested = accessor.HttpContext?.Request.Headers[ActAsHeader].ToString()?.Trim();
        if (string.IsNullOrEmpty(requested)) return (real, false);
        if (real is null) return (null, false);
        if (string.Equals(requested, real, StringComparison.OrdinalIgnoreCase)) return (real, false);

        // Asked to act as someone else: only an ADMIN, only with the switch on,
        // only as an active employee. Anything else is refused outright (the
        // request is treated as unrecognised -> 401) rather than silently
        // carrying on as the admin, so a test never runs as the wrong person.
        if (!CanActAs(employeeRepository, configuration)) return (null, false);
        var target = employeeRepository.GetByCodeAsync(requested).GetAwaiter().GetResult();
        if (target is null || !target.IsActive) return (null, false);
        return (target.EmployeeCode, true);
    }

    private static string? ResolveEmployeeCode(IHttpContextAccessor accessor, IEmployeeRepository employeeRepository)
    {
        var user = accessor.HttpContext?.User;
        if (user is null) return null;

        var oidClaim = user.FindFirst("oid")?.Value ?? user.FindFirst(
            "http://schemas.microsoft.com/identity/claims/objectidentifier")?.Value;
        if (oidClaim is null || !Guid.TryParse(oidClaim, out var oid)) return null;

        // Blocking calls are acceptable here — this runs once per request,
        // early, and keeps ICurrentUserService's synchronous property shape
        // that controllers/services depend on throughout.
        // A deactivated employee resolves to null (-> 401, "not a recognized
        // employee") so deactivation actually removes access, instead of only
        // changing a label on the Resources tab.
        var employee = employeeRepository.GetByEntraObjectIdAsync(oid).GetAwaiter().GetResult();
        if (employee is not null) return employee.IsActive ? employee.EmployeeCode : null;

        // First sign-in for this Entra identity — no Employee row has this
        // oid yet. Fall back to matching by email/UPN against an existing
        // Employee record, and link it for next time.
        var email = user.FindFirst("preferred_username")?.Value
            ?? user.FindFirst("upn")?.Value
            ?? user.FindFirst(ClaimTypes.Upn)?.Value
            ?? user.FindFirst(ClaimTypes.Email)?.Value
            ?? user.FindFirst("email")?.Value;
        if (string.IsNullOrWhiteSpace(email)) return null;

        var matchedByEmail = employeeRepository.GetByCodeOrEmailAsync(email).GetAwaiter().GetResult();
        if (matchedByEmail is null) return null; // No employee record for this Microsoft account - not auto-created.
        if (!matchedByEmail.IsActive) return null;

        matchedByEmail.EntraObjectId = oid;
        employeeRepository.SaveChangesAsync().GetAwaiter().GetResult();
        return matchedByEmail.EmployeeCode;
    }

    private static bool ResolveIsAdmin(IEmployeeRepository employeeRepository, string? employeeCode)
    {
        if (employeeCode is null) return false;
        var employee = employeeRepository.GetByCodeAsync(employeeCode).GetAwaiter().GetResult();
        if (employee is null) return false;
        return employeeRepository.HasRoleAsync(employee.EmployeeId, "ADMIN").GetAwaiter().GetResult();
    }
}
