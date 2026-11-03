using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadSupportConversationAttachment;
public sealed record UploadSupportConversationAttachmentCommand(Guid? tenant, Guid request, string name, string mediaType, byte[] content) : IRequest<SupportAttachmentView>;
