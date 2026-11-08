using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotices;
/// <summary>Notices of the association, newest first, with read statistics.</summary>
public sealed record GetNoticesQuery(Guid TenantId, int Page = 1, int PageSize = 20) : IQuery<PageResult<NoticeView>>;
