using MediatR;
using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.TenantChangeRequestUpload;
public sealed record TenantChangeRequestUploadCommand(Guid tenantId, Guid requestId, long version, string name, string mediaType, byte[] content, string? documentType = null) : IRequest<TenantChangeAttachmentInfo>;
