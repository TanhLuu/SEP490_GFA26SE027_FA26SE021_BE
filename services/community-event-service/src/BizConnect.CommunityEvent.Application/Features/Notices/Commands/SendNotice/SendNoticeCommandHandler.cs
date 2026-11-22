using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Commands.SendNotice;
public sealed class SendNoticeCommandHandler(INoticeStore notices, IOutboxStore outbox, ICommunityUnitOfWork unitOfWork,
    ICommunityAccessAuthorizer access, ICurrentActor actor, TimeProvider clock) : IRequestHandler<SendNoticeCommand, NoticeView>
{
    public async Task<NoticeView> Handle(SendNoticeCommand command, CancellationToken ct)
    {
        access.EnsureTenantPermission(command.TenantId, CommunityPermissions.CONTENT_MANAGE);
        var request = command.Request ?? throw new ArgumentException("Notice is required.");
        var now = clock.GetUtcNow();
        var notice = AssociationNoticeRules.Create(command.TenantId, actor.AccountId!.Value, request.Title, request.Body, request.Priority,
            request.AudienceType, request.PackageIds, request.ExpiringWithinDays, now);
        notices.Add(notice);
        var eventId = Guid.NewGuid();
        outbox.Append(OutboxMessageRules.CreatePending(new MessageData(eventId, NoticeMessages.Sent, 1,
            JsonSerializer.Serialize(new { eventId, tenantId = notice.TenantId, noticeId = notice.NoticeId, page = 1 }), now,
            "AssociationNotice", notice.NoticeId)));
        // The notice and its first delivery step commit together.
        await unitOfWork.SaveChangesAsync(ct);
        return NoticeMessages.View(notice, 0, 0, now);
    }
}
