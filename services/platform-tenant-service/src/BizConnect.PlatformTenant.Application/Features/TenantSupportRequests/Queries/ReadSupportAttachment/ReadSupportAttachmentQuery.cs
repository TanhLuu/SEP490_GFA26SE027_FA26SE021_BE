using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.ReadSupportAttachment;
public sealed record ReadSupportAttachmentQuery(Guid RequestId, Guid AttachmentId, Guid Actor) : IRequest<SupportAttachmentFile>;
