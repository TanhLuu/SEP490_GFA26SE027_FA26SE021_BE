
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class SupportRequest
{
    public Guid SupportRequestId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? RequesterCompanyId { get; set; }
    public Guid? RecipientTenantId { get; set; }
    public Tenant? RecipientTenant { get; set; }
    public Guid RequesterAccountId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public SupportRequestStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? ResolutionText { get; set; }
    public long Version { get; set; }
    public Tenant? Tenant { get; set; }
}
