namespace BizConnect.CompanyMembership.Application.Common;

/// <summary>Records an administrative change for the audit log, attributed to the current account.</summary>
public interface IAdminActivityLog
{
    /// <param name="action">Resource and change, e.g. MembershipPackage_UPDATED.</param>
    Task RecordAsync(string action, string resourceType, Guid? resourceId, Guid? tenantId, CancellationToken ct);
}
