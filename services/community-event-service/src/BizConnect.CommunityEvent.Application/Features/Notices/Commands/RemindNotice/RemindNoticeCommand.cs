using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Commands.RemindNotice;
/// <summary>Sends the notice again to recipients who have not opened it (at most three times, 24 hours apart).</summary>
public sealed record RemindNoticeCommand(Guid TenantId, Guid NoticeId, long Version) : ICommand<NoticeView>;
