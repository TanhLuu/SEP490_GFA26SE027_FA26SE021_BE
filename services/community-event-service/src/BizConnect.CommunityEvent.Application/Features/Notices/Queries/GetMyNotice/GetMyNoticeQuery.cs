using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotice;
/// <summary>One notice of the signed-in recipient; reading it does not mark it read (see RecordNoticeRead).</summary>
public sealed record GetMyNoticeQuery(Guid TenantId, Guid NoticeId) : IQuery<MemberNoticeView>;
