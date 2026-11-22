using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Commands.RemindNotice;
public sealed class RemindNoticeCommandHandler(INoticeStore notices, INoticeRecipientStore recipients, IOutboxStore outbox,
    ICommunityUnitOfWork unitOfWork, ICommunityAccessAuthorizer access, TimeProvider clock) : IRequestHandler<RemindNoticeCommand, NoticeView>
{
    public async Task<NoticeView> Handle(RemindNoticeCommand command, CancellationToken ct)
    {
        access.EnsureTenantPermission(command.TenantId, CommunityPermissions.CONTENT_MANAGE);
        var notice = await notices.FindAsync(command.TenantId, command.NoticeId, ct) ?? throw new NotFoundException();
        AssociationNoticeRules.EnsureVersion(notice, command.Version);
        notices.ExpectVersion(notice, command.Version);
        var now = clock.GetUtcNow();
        var unread = await recipients.UnreadCountAsync(notice.TenantId, notice.NoticeId, ct);
        AssociationNoticeRules.RecordReminder(notice, unread, now);
        var eventId = Guid.NewGuid();
        outbox.Append(OutboxMessageRules.CreatePending(new MessageData(eventId, NoticeMessages.Reminder, 1,
            JsonSerializer.Serialize(new { eventId, originalEventId = eventId, tenantId = notice.TenantId, noticeId = notice.NoticeId }), now,
            "AssociationNotice", notice.NoticeId)));
        // The version check makes two concurrent reminders impossible; the loser gets 409.
        await unitOfWork.SaveChangesAsync(ct);
        return NoticeMessages.View(notice, notice.RecipientCount - unread, unread, now);
    }
}
