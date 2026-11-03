using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportDownload;
public sealed record CompanySupportDownloadQuery(Guid companyId, Guid requestId, Guid attachmentId) : IRequest<SupportAttachmentFile>;
