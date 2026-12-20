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
public sealed class AdvanceCommunityLifecycleCommandHandler(ICommunityMaintenanceStore maintenance, IVotingStore votingStore, IOutboxStore outbox, ICommunityMaintenanceRunner runner, TimeProvider clock, ILogger<AdvanceCommunityLifecycleCommandHandler> logger, IVotingEligibilityProvider eligibility, IVotingFeatureGate feature) : IRequestHandler<AdvanceCommunityLifecycleCommand, int>
{
    public async Task<int> Handle(AdvanceCommunityLifecycleCommand command, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var voting = await maintenance.DueVotingAsync(now, ct);
        foreach (var item in voting)
        {
            const string lifecyclePhase = "voting_lifecycle";
            const string snapshotPhase = "voting_eligibility_snapshot";
            var attemptStartedAt = clock.GetUtcNow();
            var snapshotAttempted = false;
            var snapshotApplied = false;
            var snapshotCount = 0;
            var phase = lifecyclePhase;
            try
            {
                // A session opened ahead of its start takes its voter list now, from the memberships valid at this moment.
                var pending = await votingStore.FindAsync(item.TenantId, item.Id, ct);
                Guid[]? memberships = null;
                if (pending is not null && VotingSessionRules.SnapshotDue(pending, clock.GetUtcNow()))
                {
                    snapshotAttempted = true;
                    phase = snapshotPhase;
                    logger.LogInformation(
                        "Voting eligibility snapshot started. TenantId={TenantId} VotingSessionId={VotingSessionId} Phase={Phase} OpensAt={OpensAt} ClosesAt={ClosesAt}",
                        item.TenantId, item.Id, phase, pending.OpensAt, pending.ClosesAt);
                    await VoterLists.RequireCapabilityAsync(feature, item.TenantId, ct);
                    memberships = await VoterLists.ResolveAsync(eligibility, item.TenantId, new VotingEligibilityRequest(), ct);
                }

                // Counted as taken only once the transaction commits: a failed save is recorded like a failed lookup.
                snapshotApplied = await VotingAccess.WithLockAsync(votingStore, outbox, item.TenantId, item.Id, session =>
                {
                    // Both the directory call and the lock can outlast the voting window.
                    var lockedAt = clock.GetUtcNow();
                    var taken = false;
                    if (VotingSessionRules.MissedStart(session, lockedAt))
                    {
                        VotingSessionRules.CancelMissedStart(session, lockedAt);
                        outbox.Append(CommunityLifecycleMessages.VotingMissedStart(session, lockedAt));
                    }
                    else if (memberships is not null && VotingSessionRules.SnapshotDue(session, lockedAt))
                    {
                        snapshotCount = VoterLists.Take(votingStore, session, memberships, lockedAt);
                        taken = true;
                    }

                    else if (session.Status == VotingSessionStatus.OPEN && session.ClosesAt <= lockedAt)
                        VotingSessionRules.Close(session, lockedAt);
                    return Task.FromResult(taken);
                }, ct);

                if (snapshotAttempted)
                {
                    var completedAt = clock.GetUtcNow();
                    if (snapshotApplied)
                    {
                        logger.LogInformation(
                            "Voting eligibility snapshot succeeded. TenantId={TenantId} VotingSessionId={VotingSessionId} Phase={Phase} CompletedAt={CompletedAt} ElapsedMilliseconds={ElapsedMilliseconds} EligibleMembershipCount={EligibleMembershipCount}",
                            item.TenantId, item.Id, phase, completedAt, ElapsedMilliseconds(attemptStartedAt, completedAt), snapshotCount);
                    }
                    else
                    {
                        logger.LogInformation(
                            "Voting eligibility snapshot was not applied because the session was no longer due. TenantId={TenantId} VotingSessionId={VotingSessionId} Phase={Phase} CompletedAt={CompletedAt} ElapsedMilliseconds={ElapsedMilliseconds}",
                            item.TenantId, item.Id, phase, completedAt, ElapsedMilliseconds(attemptStartedAt, completedAt));
                    }
                }
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                var failedAt = clock.GetUtcNow();
                logger.LogWarning(
                    error,
                    "Voting lifecycle processing failed; the next sweep retries it. TenantId={TenantId} VotingSessionId={VotingSessionId} Phase={Phase} FailedAt={FailedAt} ElapsedMilliseconds={ElapsedMilliseconds} ErrorType={ErrorType} ErrorCode={ErrorCode}",
                    item.TenantId, item.Id, phase, failedAt, ElapsedMilliseconds(attemptStartedAt, failedAt), error.GetType().Name, snapshotAttempted ? VoterLists.FailureCode(error) : null);
                // Organizers see the failure on the session and can retry it themselves.
                if (snapshotAttempted && !snapshotApplied)
                    await VoterLists.TryRecordFailureAsync(votingStore, item.TenantId, item.Id, error, failedAt, logger, ct);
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

    private static long ElapsedMilliseconds(DateTimeOffset startedAt, DateTimeOffset completedAt) =>
        Math.Max(0L, (long)(completedAt - startedAt).TotalMilliseconds);
}
