using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.SupportConversations.Queries.SupportConversationMessages;
public sealed record SupportConversationMessagesQuery(Guid? tenant, Guid request, int page, int size) : IRequest<SupportMessagePage>;
