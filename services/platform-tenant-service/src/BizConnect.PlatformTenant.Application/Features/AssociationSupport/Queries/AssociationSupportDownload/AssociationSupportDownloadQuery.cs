using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Queries.AssociationSupportDownload;
public sealed record AssociationSupportDownloadQuery(Guid tenant, Guid id, Guid attachment) : IRequest<SupportAttachmentFile>;
