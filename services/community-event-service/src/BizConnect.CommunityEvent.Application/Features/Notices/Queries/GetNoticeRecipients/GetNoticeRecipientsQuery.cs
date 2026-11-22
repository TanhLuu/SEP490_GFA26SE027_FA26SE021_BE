using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNoticeRecipients;
/// <summary>Recipients of a notice with their read time; <see cref="UnreadOnly"/> lists who has not opened it yet.</summary>
public sealed record GetNoticeRecipientsQuery(Guid TenantId, Guid NoticeId, bool UnreadOnly = false, int Page = 1, int PageSize = 20)
    : IQuery<PageResult<NoticeRecipientView>>;
