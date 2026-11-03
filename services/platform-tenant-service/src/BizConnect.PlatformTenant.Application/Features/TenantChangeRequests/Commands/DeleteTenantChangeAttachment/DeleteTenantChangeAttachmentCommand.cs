using MediatR;


namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.DeleteTenantChangeAttachment;
public sealed record DeleteTenantChangeAttachmentCommand(Guid tenantId, Guid requestId, Guid attachmentId, long version) : IRequest;
