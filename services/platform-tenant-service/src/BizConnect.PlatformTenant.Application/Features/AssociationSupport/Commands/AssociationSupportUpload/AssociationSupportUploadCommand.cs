using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Commands.AssociationSupportUpload;
public sealed record AssociationSupportUploadCommand(Guid tenant, Guid id, string name, string mediaType, byte[] content) : IRequest<SupportAttachmentView>;
