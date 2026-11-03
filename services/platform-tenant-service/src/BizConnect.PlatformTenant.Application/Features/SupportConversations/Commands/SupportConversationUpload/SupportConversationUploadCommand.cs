using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.SupportConversations.Commands.SupportConversationUpload;
public sealed record SupportConversationUploadCommand(Guid? tenant, Guid request, string name, string mediaType, byte[] content) : IRequest<SupportAttachmentView>;
