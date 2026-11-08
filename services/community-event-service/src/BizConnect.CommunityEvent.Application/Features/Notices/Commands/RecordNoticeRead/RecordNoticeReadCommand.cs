using BizConnect.CommunityEvent.Application.Abstractions.Messaging;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Commands.RecordNoticeRead;
/// <summary>The signed-in recipient opened the notice; only the first opening is recorded.</summary>
public sealed record RecordNoticeReadCommand(Guid TenantId, Guid NoticeId) : ICommand;
