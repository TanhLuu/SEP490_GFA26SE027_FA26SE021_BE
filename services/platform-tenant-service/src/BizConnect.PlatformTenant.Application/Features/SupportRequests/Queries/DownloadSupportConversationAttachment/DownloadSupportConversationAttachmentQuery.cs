using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadSupportConversationAttachment;
public sealed record DownloadSupportConversationAttachmentQuery(Guid? tenant, Guid request, Guid attachment) : IRequest<SupportAttachmentFile>;
