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

namespace BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchSurveyAnnouncement;
public sealed class DispatchSurveyAnnouncementCommandHandler(IAnnouncementDeliveryStore delivery, IAnnouncementObjectStore objects, ISurveyAudiencePageReader members, ISurveyAnnouncementClient client, IOutboxStore outbox, TimeProvider clock, ICommunityPackagePolicy tenants) : IRequestHandler<DispatchSurveyAnnouncementCommand, bool>
{
    public Task<bool> Handle(DispatchSurveyAnnouncementCommand command, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return delivery.WithSurveyAnnouncementAsync(now, async message =>
        {
            if (message is null)
                return false;
            try
            {
                using var json = JsonDocument.Parse(message.Payload);
                var fact = json.RootElement;
                var tenant = fact.GetProperty("tenantId").GetGuid();
                var surveyId = fact.GetProperty("surveyId").GetGuid();
                var page = fact.GetProperty("page").GetInt32();
                var after = fact.TryGetProperty("after", out var last) && last.ValueKind == JsonValueKind.String ? last.GetGuid() : (Guid?)null;
                var original = fact.GetProperty("originalEventId").GetGuid();
                var standing = await tenants.StandingAsync(tenant, ct);
                var survey = await objects.SurveyAsync(tenant, surveyId, ct);
                // Written when the survey was opened, due when its time to answer starts.
                var reach = MemberInvitations.Reach(standing, survey?.OpensAt > message.OccurredAt ? survey.OpensAt.Value : message.OccurredAt);
                if (MemberInvitations.Settled(message, survey is null || !SurveyRules.AcceptsResponses(survey, now), reach, now))
                    return true;
                var recipients = await members.PageAsync(survey!, page, after, ct);
                if (recipients.AccountIds.Length > 0)
                    await client.NotifyAsync(BatchId(original, page), survey!, recipients.AccountIds, ct);
                if (recipients.HasMore)
                {
                    if (page >= 10000)
                        throw new ExternalDependencyUnavailableException();
                    var next = BatchId(original, page + 1);
                    outbox.Append(OutboxMessageRules.CreatePending(new(next, "CommunitySurveyOpened", 1, JsonSerializer.Serialize(new { tenantId = tenant, surveyId, page = page + 1, originalEventId = original, after = recipients.NextAfter }), clock.GetUtcNow(), "Survey", surveyId)));
                }

                OutboxMessageRules.MarkPublished(message, clock.GetUtcNow());
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                OutboxMessageRules.ScheduleRetry(message, "SURVEY_ANNOUNCEMENT_UNAVAILABLE", clock.GetUtcNow());
            }

            return true;
        }, ct);
    }

    public static Guid BatchId(Guid original, int page) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"community-survey:{original:D}:{page}")).AsSpan(0, 16));
}
