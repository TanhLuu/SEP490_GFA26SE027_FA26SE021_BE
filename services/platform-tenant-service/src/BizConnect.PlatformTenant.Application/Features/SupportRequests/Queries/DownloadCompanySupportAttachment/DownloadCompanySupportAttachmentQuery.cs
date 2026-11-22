using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadCompanySupportAttachment;
public sealed record DownloadCompanySupportAttachmentQuery(Guid companyId, Guid requestId, Guid attachmentId) : IRequest<SupportAttachmentFile>;
