using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Commands.SendNotice;
/// <summary>An association manager sends a notice to the chosen audience; recipients are resolved and notified in the background.</summary>
public sealed record SendNoticeCommand(Guid TenantId, NoticeWriteRequest Request) : ICommand<NoticeView>;
