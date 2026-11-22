using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.DownloadTenantChangeAttachment;
public sealed record DownloadTenantChangeAttachmentQuery(Guid? tenantId, Guid requestId, Guid attachmentId) : IRequest<TenantChangeAttachmentFile>;
