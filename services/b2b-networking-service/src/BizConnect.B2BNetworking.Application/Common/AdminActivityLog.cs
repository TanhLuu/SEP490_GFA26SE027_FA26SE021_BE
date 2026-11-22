namespace BizConnect.B2BNetworking.Application.Common;

/// <summary>Records an administrative change for the audit log, attributed to the current account.</summary>
public interface IAdminActivityLog
{
    /// <param name="action">Resource and change, e.g. MeasurementUnit_CREATED.</param>
    Task RecordAsync(string action, string resourceType, Guid? resourceId, Guid? tenantId, CancellationToken ct);
}
