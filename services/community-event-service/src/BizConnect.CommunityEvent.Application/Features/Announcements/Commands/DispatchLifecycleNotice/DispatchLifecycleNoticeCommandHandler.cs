using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements;

namespace BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchLifecycleNotice;
/// <summary>Notices about an event, a vote or a survey. One that asks for something or tells how things stand is dropped when
/// that is no longer so; a cancellation or a recorded refund is delivered however late.</summary>
public sealed class DispatchLifecycleNoticeCommandHandler(IAnnouncementDeliveryStore delivery, IAnnouncementObjectStore objects, IParticipantDirectory names, ILifecycleNotificationClient client, IOutboxStore outbox, TimeProvider clock, ISurveyAudiencePageReader surveyMembers, IEventRegistrationStore registrations, ICommunityPackagePolicy tenants, IEventAnnouncementClient currentMembers) : IRequestHandler<DispatchLifecycleNoticeCommand, bool>
{
    public Task<bool> Handle(DispatchLifecycleNoticeCommand command, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return delivery.WithLifecycleNoticeAsync(now, async message =>
        {
            if (message is null)
                return false;
            try
            {
                var notice = JsonSerializer.Deserialize<CommunityLifecycleNotice>(message.Payload) ?? throw new InvalidOperationException();
                // Kept on the following pages too: an invitation that has waited leaves out whoever left the association meanwhile.
                notice = notice with { Late = notice.Late || message.LastError is not null };
                var dueAt = notice.NotBefore > message.OccurredAt ? notice.NotBefore : message.OccurredAt;
                var recipients = notice.AccountIds;
                BizConnect.CommunityEvent.Domain.Integration.OutboxMessage? continuation = null;
                if (notice.ObjectType == "EVENT")
                {
                    // Notification takes a limited number of recipients per notice: the rest follow, from the same fixed list.
                    recipients = notice.AccountIds.Take(MaxRecipients).ToArray();
                    if (notice.AccountIds.Length > MaxRecipients)
                    {
                        var next = notice with { Page = notice.Page + 1, AccountIds = notice.AccountIds[MaxRecipients..] };
                        continuation = CommunityLifecycleMessages.Create(PageId(next), next, now);
                    }

                    // Reminders written before notices had a condition are known by their heading.
                    var condition = notice.Condition ?? (notice.Heading == CommunityLifecycleMessages.EventReminderHeading ? new(EventNoticeCondition.Reminder) : null);
                    if (condition is not null)
                    {
                        var reminder = condition.Kind == EventNoticeCondition.Reminder;
                        // Paying, the joining link and coming to the event all need the association to operate.
                        var payment = condition.RegistrationStatus == nameof(EventRegistrationStatus.PENDING_PAYMENT);
                        var reach = reminder || payment || condition.Kind == EventNoticeCondition.LinkChange
                            ? await MemberInvitations.ReachAsync(tenants, notice.TenantId, dueAt, ct) : MemberReach.Open;
                        // A failed read throws and the notice is retried; only what was read decides that it is out of date.
                        var e = await objects.EventAsync(notice.TenantId, notice.ObjectId, ct);
                        if (MemberInvitations.Settled(message, e is null || !await StillTrueAsync(notice, condition, e, now, ct), reach, now, payment ? TimeSpan.FromMinutes(1) : null))
                            return true;
                        if (reminder)
                            notice = notice with { Title = CommunityLifecycleMessages.EventReminderText(e!.Title, e.StartsAt, e.VenueName ?? e.AddressText ?? (e.OnlineUrl is null ? null : "trực tuyến")) };
                        if (condition.Kind is EventNoticeCondition.Reminder or EventNoticeCondition.ScheduleChange or EventNoticeCondition.LinkChange)
                            recipients = recipients.Intersect((await registrations.LifecycleRegistrationsAsync(notice.ObjectId, ct))
                                .Where(r => r.Status == EventRegistrationStatus.CONFIRMED || condition.Kind != EventNoticeCondition.LinkChange && r.Status == EventRegistrationStatus.PENDING_PAYMENT ||
                                    condition.Kind == EventNoticeCondition.ScheduleChange && r.Status == EventRegistrationStatus.WAITLISTED)
                                .Select(r => r.AccountId)).ToArray();
                    }
                }
                else if (notice.ObjectType == "VOTING_SESSION" && notice.AccountIds.Length > 0)
                {
                    var admins = await names.AssociationAdminsAsync(notice.TenantId, ct);
                    recipients = admins.Concat(notice.AccountIds).Where(id => id != Guid.Empty).Distinct().ToArray();
                }
                else if (notice.ObjectType == "VOTING_SESSION")
                {
                    var toVote = notice.TopicCode == "VOTING_OPENED" || notice.PendingOnly;
                    var invites = toVote || notice.TopicCode == "VOTING_RESULTS_PUBLISHED";
                    var standing = invites ? await tenants.StandingAsync(notice.TenantId, ct) : null;
                    var session = await objects.VotingAsync(notice.TenantId, notice.ObjectId, ct) ?? throw new InvalidOperationException();
                    // A vote whose time overlapped a suspension is about to be cancelled, also when the association works again by now.
                    if (standing is not null && MemberInvitations.Settled(message, toVote && (session.Status != VotingSessionStatus.OPEN || now >= session.ClosesAt ||
                        VotingAccess.Interrupted(standing, session, now)), MemberInvitations.Reach(standing, dueAt), now))
                        return true;

                    var members = await delivery.VotingMembersAsync(notice.ObjectId, notice.After, 101, ct, notice.PendingOnly);
                    recipients = (await names.ReadAsync(notice.TenantId, members.Take(100).ToArray(), [], ct)).Where(n => n.AccountId is not null).Select(n => n.AccountId!.Value).Distinct().ToArray();
                    if (invites && notice.Late && recipients.Length > 0)
                        recipients = recipients.Intersect(await currentMembers.MemberOwnersAsync(notice.TenantId, ct)).ToArray();
                    if (members.Length > 100)
                    {
                        var next = notice with
                        {
                            Page = notice.Page + 1,
                            After = members[99]
                        };
                        var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"community-lifecycle:{notice.OriginalEventId:D}:{next.Page}")).AsSpan(0, 16));
                        continuation = CommunityLifecycleMessages.Create(id, next, now);
                    }
                }

                else if (notice.ObjectType == "SURVEY")
                {
                    var reach = notice.PendingOnly ? await MemberInvitations.ReachAsync(tenants, notice.TenantId, dueAt, ct) : MemberReach.Open;
                    var survey = await objects.SurveyAsync(notice.TenantId, notice.ObjectId, ct) ?? throw new InvalidOperationException();
                    // A reminder is pointless once the survey stops accepting answers.
                    if (MemberInvitations.Settled(message, notice.PendingOnly && !SurveyRules.AcceptsResponses(survey, now), reach, now))
                        return true;

                    var page = await surveyMembers.PageAsync(survey, notice.Page, notice.After, ct);
                    recipients = page.AccountIds;
                    if (notice.PendingOnly)
                    {
                        // Only the owners of companies that have not answered yet.
                        var answered = await delivery.SurveyRespondentsAsync(survey.SurveyId, page.CompanyIds, ct);
                        var pending = page.CompanyIds.Except(answered).ToArray();
                        recipients = (await names.ReadAsync(notice.TenantId, [], pending, ct)).Where(n => n.AccountId is not null).Select(n => n.AccountId!.Value).Distinct().ToArray();
                    }
                    if (page.HasMore)
                    {
                        var next = notice with
                        {
                            Page = notice.Page + 1,
                            After = page.NextAfter
                        };
                        var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"community-lifecycle:{notice.OriginalEventId:D}:{next.Page}")).AsSpan(0, 16));
                        continuation = CommunityLifecycleMessages.Create(id, next, now);
                    }
                }

                if (recipients.Length > 0)
                    await client.NotifyAsync(message.EventId, notice, recipients, ct);
                if (continuation is not null)
                    outbox.Append(continuation);
                OutboxMessageRules.MarkPublished(message, now);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                OutboxMessageRules.ScheduleRetry(message, "COMMUNITY_LIFECYCLE_DELIVERY_UNAVAILABLE", now);
            }

            return true;
        }, ct);
    }

    private async Task<bool> StillTrueAsync(CommunityLifecycleNotice notice, EventNoticeCondition condition, Event e, DateTimeOffset now, CancellationToken ct)
    {
        if (e.Status is EventStatus.CANCELLING or EventStatus.CANCELLED)
            return false;
        switch (condition.Kind)
        {
            // Moved: the registrants were told, and are reminded of the new time when it comes.
            case EventNoticeCondition.Reminder:
                return e.Status is EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED && now < e.StartsAt &&
                    (condition.StartsAt is { } startsAt ? startsAt == e.StartsAt : notice.Title.Contains(CommunityLifecycleMessages.EventStart(e.StartsAt), StringComparison.Ordinal));
            // The latest change says everything; an earlier one still waiting would bring the old time or place back.
            case EventNoticeCondition.ScheduleChange or EventNoticeCondition.LinkChange:
                return now < e.EndsAt && !await delivery.NewerEventChangeAsync(e.EventId, condition.Kind, notice.OriginalEventId, notice.NotBefore, ct);
            // This registration, not another one of the same company: it may have been cancelled and made again.
            case EventNoticeCondition.Registration:
                return await registrations.RegistrationByIdAsync(e.EventId, condition.RegistrationId ?? Guid.Empty, ct) is { } registration &&
                    registration.Status.ToString() == condition.RegistrationStatus &&
                    (registration.Status != EventRegistrationStatus.PENDING_PAYMENT || registration.HoldExpiresAt is null || now < registration.HoldExpiresAt);
            case EventNoticeCondition.OutcomePending:
                return e.Status == EventStatus.CLOSED;
            default:
                return true;
        }
    }

    private const int MaxRecipients = 1000;
    private static Guid PageId(CommunityLifecycleNotice page) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"community-lifecycle:{page.OriginalEventId:D}:{page.Page}")).AsSpan(0, 16));
}
