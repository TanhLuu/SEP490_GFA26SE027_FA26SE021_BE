namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
/// <summary>One service's storage for an association. <paramref name = "Status"/>: SHARED, MISSING, PROVISIONING, READY,
/// FAILED, DISABLED (provisioning not enabled for that service) or UNREACHABLE (the service did not answer).</summary>
public sealed record TenantStorageServiceStatus(string Service, string Status, string? FailureCode);
