using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadCompanySupportAttachment;
public sealed record UploadCompanySupportAttachmentCommand(Guid companyId, Guid requestId, string name, string mediaType, byte[] content) : IRequest<SupportAttachmentView>;
