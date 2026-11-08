using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotices;
/// <summary>The signed-in member's notices from the association: unread important ones first, then newest.</summary>
public sealed record GetMyNoticesQuery(Guid TenantId, int Page = 1, int PageSize = 20) : IQuery<PageResult<MemberNoticeView>>;
