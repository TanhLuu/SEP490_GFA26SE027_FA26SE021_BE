using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
public sealed record TenantChangeRequestView(TenantChangeRequest Request, TenantCurrentValues Current, IReadOnlyList<TenantChangeAttachmentInfo> Attachments, string? TenantName = null);
