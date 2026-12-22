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
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using Microsoft.Extensions.Logging;

namespace BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
public sealed class AdvanceCommunityLifecycleCommandHandler(ICommunityMaintenanceStore maintenance, IVotingStore votingStore, IOutboxStore outbox, ICommunityMaintenanceRunner runner, TimeProvider clock, ILogger<AdvanceCommunityLifecycleCommandHandler> logger, IVotingEligibilityProvider eligibility, IVotingFeatureGate feature, ICommunityPackagePolicy tenants) : IRequestHandler<AdvanceCommunityLifecycleCommand, int>
{
    public async Task<int> Handle(AdvanceCommunityLifecycleCommand command, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var standings = new Dictionary<Guid, TenantStanding?>();
        await CancelInterruptedVotingAsync(standings, now, ct);
        // While the association's status is unknown nothing is closed or published; the next sweep asks again.
        var voting = await WhereAsync(await maintenance.DueVotingAsync(now, ct), v => v.TenantId, standing => standing is not null, standings, ct);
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
                var standing = standings[item.TenantId]!;
                var historyReadAt = now;
                if (pending is not null && VotingSessionRules.SnapshotDue(pending, clock.GetUtcNow()))
                {
                    snapshotAttempted = true;
                    phase = snapshotPhase;
                    logger.LogInformation(
                        "Voting eligibility snapshot started. TenantId={TenantId} VotingSessionId={VotingSessionId} Phase={Phase} OpensAt={OpensAt} ClosesAt={ClosesAt}",
                        item.TenantId, item.Id, phase, pending.OpensAt, pending.ClosesAt);
                    await VoterLists.RequireCapabilityAsync(feature, item.TenantId, ct);
                    memberships = await VoterLists.ResolveAsync(eligibility, item.TenantId, new VotingEligibilityRequest(), ct);
                    // Read again after the lookup, which can be slow: the association may have been suspended and restored meanwhile.
                    historyReadAt = clock.GetUtcNow();
                    standing = await VoterLists.StandingAsync(tenants, item.TenantId, ct);
                }

                // Counted as taken only once the transaction commits: a failed save is recorded like a failed lookup.
                snapshotApplied = await VotingAccess.WithLockAsync(votingStore, outbox, item.TenantId, item.Id, session =>
                {
                    // Both the directory call and the lock can outlast the voting window.
                    var lockedAt = clock.GetUtcNow();
                    var taken = false;
                    // Also when the first attempt to cancel it failed: an interrupted session never goes on or gets a result.
                    if (CancelIfInterrupted(session, standing, lockedAt))
                        return Task.FromResult(false);
                    if (VotingSessionRules.MissedStart(session, lockedAt))
                    {
                        VotingSessionRules.CancelMissedStart(session, lockedAt);
                        outbox.Append(CommunityLifecycleMessages.VotingMissedStart(session, lockedAt));
                    }
                    else if (memberships is not null && VotingSessionRules.SnapshotDue(session, lockedAt))
                    {
                        snapshotCount = VoterLists.Take(votingStore, session, memberships, lockedAt, historyReadAt);
                        taken = true;
                    }

                    // Only one that ended before this sweep read the history, so no interruption of its voting time is missed.
                    else if (session.Status == VotingSessionStatus.OPEN && session.ClosesAt <= now)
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
        // A suspended association cannot be opened by its members, so they are not invited back to it.
        var reminders = await WhereAsync(await maintenance.DueRemindersAsync(now, ct), r => r.TenantId, standing => standing is { IsActive: true }, standings, ct);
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

    /// <summary>Voters lose access while their association does not operate, so a vote whose time overlaps such a period is
    /// cancelled without a result, also when the association works again by now. Any other vote is finished as usual.</summary>
    private async Task CancelInterruptedVotingAsync(Dictionary<Guid, TenantStanding?> standings, DateTimeOffset now, CancellationToken ct)
    {
        var started = await WhereAsync(await maintenance.StartedVotingAsync(now, ct), v => v.TenantId, standing => standing is { Interruptions.Count: > 0 }, standings, ct);
        foreach (var item in started)
        {
            try
            {
                await VotingAccess.WithLockAsync(votingStore, outbox, item.TenantId, item.Id,
                    session => Task.FromResult(CancelIfInterrupted(session, standings[item.TenantId]!, clock.GetUtcNow())), ct);
            }
            catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogWarning(error, "Voting of a suspended association could not be cancelled; the next sweep retries it. TenantId={TenantId} VotingSessionId={VotingSessionId}", item.TenantId, item.Id);
            }
        }
    }

    private bool CancelIfInterrupted(VotingSession session, TenantStanding standing, DateTimeOffset now)
    {
        if (!VotingAccess.Interrupted(standing, session, now))
            return false;
        VotingSessionRules.Cancel(session, VotingSessionRules.SuspendedReason);
        outbox.Append(CommunityLifecycleMessages.VotingMissedStart(session, now));
        if (session.EligibilitySnapshottedAt is not null)
            outbox.Append(CommunityLifecycleMessages.VotingUpdate(session, VotingSessionRules.SuspendedReason, now));
        return true;
    }

    /// <summary>Keeps the items whose association satisfies the condition; each association is asked for once per sweep, null when unknown.</summary>
    private async Task<IReadOnlyList<T>> WhereAsync<T>(IReadOnlyList<T> items, Func<T, Guid> tenantOf, Func<TenantStanding?, bool> condition,
        Dictionary<Guid, TenantStanding?> standings, CancellationToken ct)
    {
        foreach (var tenant in items.Select(tenantOf).Distinct().Where(t => !standings.ContainsKey(t)).ToArray())
        {
            try
            {
                standings[tenant] = await tenants.StandingAsync(tenant, ct);
            }
            catch (ExternalDependencyUnavailableException)
            {
                standings[tenant] = null;
                logger.LogWarning("The status of association {TenantId} is unavailable; the next sweep retries its voting and reminders.", tenant);
            }
        }

        return items.Where(item => condition(standings[tenantOf(item)])).ToArray();
    }

    private static long ElapsedMilliseconds(DateTimeOffset startedAt, DateTimeOffset completedAt) =>
        Math.Max(0L, (long)(completedAt - startedAt).TotalMilliseconds);
}
