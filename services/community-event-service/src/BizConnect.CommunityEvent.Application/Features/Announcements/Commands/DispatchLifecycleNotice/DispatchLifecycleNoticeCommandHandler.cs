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
public sealed class DispatchLifecycleNoticeCommandHandler(IAnnouncementDeliveryStore delivery, IAnnouncementObjectStore objects, IParticipantDirectory names, ILifecycleNotificationClient client, IOutboxStore outbox, TimeProvider clock, ISurveyAudiencePageReader surveyMembers) : IRequestHandler<DispatchLifecycleNoticeCommand, bool>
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
                var recipients = notice.AccountIds;
                BizConnect.CommunityEvent.Domain.Integration.OutboxMessage? continuation = null;
                if (notice.ObjectType == "VOTING_SESSION" && notice.AccountIds.Length > 0)
                {
                    var admins = await names.AssociationAdminsAsync(notice.TenantId, ct);
                    recipients = admins.Concat(notice.AccountIds).Where(id => id != Guid.Empty).Distinct().ToArray();
                }
                else if (notice.ObjectType == "VOTING_SESSION")
                {
                    var session = await objects.VotingAsync(notice.TenantId, notice.ObjectId, ct) ?? throw new InvalidOperationException();
                    if ((notice.TopicCode == "VOTING_OPENED" || notice.PendingOnly) && (session.Status != VotingSessionStatus.OPEN || now >= session.ClosesAt))
                    {
                        OutboxMessageRules.MarkPublished(message, now);
                        return true;
                    }

                    var members = await delivery.VotingMembersAsync(notice.ObjectId, notice.After, 101, ct, notice.PendingOnly);
                    recipients = (await names.ReadAsync(notice.TenantId, members.Take(100).ToArray(), [], ct)).Where(n => n.AccountId is not null).Select(n => n.AccountId!.Value).Distinct().ToArray();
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
                    var survey = await objects.SurveyAsync(notice.TenantId, notice.ObjectId, ct) ?? throw new InvalidOperationException();
                    // A reminder is pointless once the survey stops accepting answers.
                    if (notice.PendingOnly && !SurveyRules.AcceptsResponses(survey, now))
                    {
                        OutboxMessageRules.MarkPublished(message, now);
                        return true;
                    }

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
}
