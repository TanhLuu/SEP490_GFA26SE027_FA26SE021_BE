using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UploadTenantChangeAttachment;
public sealed record UploadTenantChangeAttachmentCommand(Guid tenantId, Guid requestId, long version, string name, string mediaType, byte[] content, string? documentType = null) : IRequest<TenantChangeAttachmentInfo>;
