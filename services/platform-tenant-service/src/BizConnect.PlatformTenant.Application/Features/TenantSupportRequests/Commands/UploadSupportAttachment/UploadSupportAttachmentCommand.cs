using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.UploadSupportAttachment;
public sealed record UploadSupportAttachmentCommand(Guid? TenantId, Guid RequestId, Guid Actor, bool Requester, string FileName, string MediaType, byte[] Content, DateTimeOffset Now) : IRequest<SupportAttachmentView>;
