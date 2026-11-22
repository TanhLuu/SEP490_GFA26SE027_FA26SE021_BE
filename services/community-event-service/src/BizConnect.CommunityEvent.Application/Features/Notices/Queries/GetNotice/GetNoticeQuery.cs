using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotice;
public sealed record GetNoticeQuery(Guid TenantId, Guid NoticeId) : IQuery<NoticeView>;
