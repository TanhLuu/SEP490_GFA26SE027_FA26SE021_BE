using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using Microsoft.Extensions.Logging;

namespace BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
public sealed class AdvanceCommunityLifecycleCommandHandler(ICommunityMaintenanceStore maintenance, IVotingStore votingStore, IOutboxStore outbox, ICommunityMaintenanceRunner runner, TimeProvider clock, ILogger<AdvanceCommunityLifecycleCommandHandler> logger, IVotingEligibilityProvider eligibility) : IRequestHandler<AdvanceCommunityLifecycleCommand, int>
{
    public async Task<int> Handle(AdvanceCommunityLifecycleCommand command, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var voting = await maintenance.DueVotingAsync(now, ct);
        foreach (var item in voting)
        {
            try
            {
                // A session opened ahead of its start takes its voter list now, from the memberships valid at this moment.
                var pending = await votingStore.FindAsync(item.TenantId, item.Id, ct);
                Guid[]? memberships = null;
                if (pending is not null && VotingSessionRules.SnapshotDue(pending, clock.GetUtcNow()))
                {
                    var resolved = await eligibility.ResolveEligibleMembershipsAsync(item.TenantId, new VotingEligibilityRequest(), ct);
                    if (resolved is null || resolved.Any(id => id == Guid.Empty))
                        throw new ExternalDependencyUnavailableException();
                    memberships = resolved.Distinct().ToArray();
                }

                await VotingAccess.WithLockAsync(votingStore, outbox, item.TenantId, item.Id, session =>
                {
                    // Both the directory call and the lock can outlast the voting window.
                    var lockedAt = clock.GetUtcNow();
                    if (VotingSessionRules.MissedStart(session, lockedAt))
                    {
                        VotingSessionRules.CancelMissedStart(session, lockedAt);
                        outbox.Append(CommunityLifecycleMessages.VotingMissedStart(session, lockedAt));
                    }
                    else if (memberships is not null && VotingSessionRules.SnapshotDue(session, lockedAt))
                    {
                        var snapshot = VotingSessionRules.Snapshot(session, memberships, lockedAt);
                        votingStore.AddSnapshot(snapshot, snapshot.Select(e => VoteParticipationRules.Create(e.VoteEligibilityId)).ToArray());
                    }

                    else if (session.Status == VotingSessionStatus.OPEN && session.ClosesAt <= lockedAt)
                        VotingSessionRules.Close(session, lockedAt);
                    return Task.FromResult(true);
                }, ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                logger.LogWarning("A voting session could not take its voter list or close; the next sweep retries it.");
            }
        }
        var events = await maintenance.DueEventsAsync(now, ct);
        foreach (var item in events)
        {
            try
            {
                await runner.RunEventAsync(item.TenantId, item.Id, now, ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                logger.LogWarning("Lifecycle processing for event {EventId} will retry on the next sweep.", item.Id);
            }
        }

        // One day ahead: registrants of an event, and companies that have not voted or answered, are reminded once.
        var reminders = await maintenance.DueRemindersAsync(now, ct);
        foreach (var reminder in reminders)
        {
            try
            {
                OutboxMessage? notice = reminder.ObjectType switch
                {
                    "EVENT" => await maintenance.EventRegistrantAccountsAsync(reminder.Id, ct) is { Length: > 0 } accounts
                        ? CommunityLifecycleMessages.EventReminder(reminder.TenantId, reminder.Id, reminder.Title, reminder.At, reminder.Place, accounts, now)
                        : null,
                    "VOTING_SESSION" => CommunityLifecycleMessages.VotingReminder(reminder.TenantId, reminder.Id, reminder.Title, reminder.At, now),
                    _ => CommunityLifecycleMessages.SurveyReminder(reminder.TenantId, reminder.Id, reminder.Title, reminder.At, now)
                };
                await maintenance.RecordReminderAsync(reminder, notice, now, ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                logger.LogWarning("A community reminder could not be recorded; the next sweep retries it.");
            }
        }

        return voting.Count + events.Count;
    }
}
