using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadAssociationSupportAttachment;
public sealed record DownloadAssociationSupportAttachmentQuery(Guid tenant, Guid id, Guid attachment) : IRequest<SupportAttachmentFile>;
