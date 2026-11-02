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
public sealed class AdvanceCommunityLifecycleCommandHandler(ICommunityMaintenanceStore maintenance, IVotingStore votingStore, ICommunityMaintenanceRunner runner, TimeProvider clock, ILogger<AdvanceCommunityLifecycleCommandHandler> logger) : IRequestHandler<AdvanceCommunityLifecycleCommand, int>
{
    public async Task<int> Handle(AdvanceCommunityLifecycleCommand command, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var voting = await maintenance.DueVotingAsync(now, ct);
        foreach (var item in voting)
            await votingStore.WithLockedAsync(item.TenantId, item.Id, entity =>
            {
                var session = entity ?? throw new NotFoundException();
                if (session.Status == VotingSessionStatus.OPEN && session.ClosesAt <= now)
                    VotingSessionRules.Close(session, now);
                return Task.FromResult(true);
            }, ct);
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
                logger.LogWarning("An event lifecycle update failed; its payment holds remain reserved and other events continue.");
            }
        }

        return voting.Count + events.Count;
    }
}
