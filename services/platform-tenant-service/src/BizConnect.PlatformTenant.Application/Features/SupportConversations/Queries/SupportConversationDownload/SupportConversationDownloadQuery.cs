using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.SupportConversations.Queries.SupportConversationDownload;
public sealed record SupportConversationDownloadQuery(Guid? tenant, Guid request, Guid attachment) : IRequest<SupportAttachmentFile>;
