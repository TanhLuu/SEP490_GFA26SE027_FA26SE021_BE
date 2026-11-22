using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadAssociationSupportAttachment;
public sealed record UploadAssociationSupportAttachmentCommand(Guid tenant, Guid id, string name, string mediaType, byte[] content) : IRequest<SupportAttachmentView>;
