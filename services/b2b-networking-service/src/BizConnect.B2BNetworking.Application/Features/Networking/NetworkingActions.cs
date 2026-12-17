using System.Text.Json;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;

namespace BizConnect.B2BNetworking.Application.Features.Networking;

public sealed record NetworkingOptions(int RetryCooldownSeconds = 900);

/// <summary>Steps the introduction and connection use cases share: responding to an introduction, moving a connection
/// to its next state, and the lifecycle events they publish.</summary>
public sealed class NetworkingActions(ICurrentActor actor, IBusinessNeedStore needs, INetworkingStore repository,
    INetworkingUnitOfWork unitOfWork, IOutboxStore outbox, IClock clock, IMessagingStore messaging, Meetings.MeetingActions meetings,
    IEventConnectionVerifier events)
{
    public Task<IntroductionView> RespondIntroductionAsync(Guid company, Guid id, bool accept, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, company);
        return NetworkingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var introduction = await repository.GetIntroductionAsync(id, token);
            if (introduction is null || introduction.ToCompanyId != company) throw new RequestFailure(404, "INTRODUCTION_NOT_FOUND");
            if (!await needs.IsCompanyActiveAsync(company, token)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
            introduction.Respond(company, accept);
            await IntroductionEventAsync(introduction, "Responded", token);
            return IntroductionView.From(introduction);
        }, ct));
    }

    private async Task EnsureInvitationEligibleAsync(Connection connection, Guid recipient, CancellationToken ct)
    {
        var sender = connection.RequestedByCompanyId;
        if (!await needs.IsCompanyActiveAsync(sender, ct))
            throw new RequestFailure(403, "ACTIVE_COMPANIES_REQUIRED");

        var source = await repository.InvitationSourceAsync(connection, ct);
        if (source?.TenantId is not Guid tenant)
            throw new RequestFailure(409, "CONNECTION_SOURCE_UNAVAILABLE");

        if (source.SourceType == ConnectionSourceType.EVENT)
        {
            if (source.SourceRefId is not Guid eventId) throw new RequestFailure(403, "EVENT_CONTEXT_PROOF_REQUIRED");
            var proof = await events.VerifyAsync(eventId, tenant, sender, recipient, ct);
            if (proof.EventId != eventId || proof.TenantId != tenant || proof.Pair != connection.Pair())
                throw new RequestFailure(403, "EVENT_CONTEXT_PROOF_REQUIRED");
            if (proof.AllowsCrossAssociation) return;
        }

        if (!await needs.AreScopesEligibleAsync(sender, [tenant], ct) ||
            !await needs.AreScopesEligibleAsync(recipient, [tenant], ct))
            throw new RequestFailure(403, "SAME_TENANT_MEMBERSHIP_REQUIRED");
    }

    public Task<ConnectionView> TransitionAsync(Guid company, Guid id, string next, long expected, CancellationToken ct, string? requiredStatus = null)
    {
        var account = NetworkingExecution.Owner(actor, company);
        return NetworkingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var connection = await repository.GetConnectionAsync(company, id, token) ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
            ConnectionPrivacy.RequireAvailableTo(connection, company);
            if (requiredStatus is not null && connection.Status.ToString() != requiredStatus) throw new RequestFailure(409, "CONNECTION_STATE_CONFLICT");
            if (!await needs.IsCompanyActiveAsync(company, token)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
            var before = connection.Status;
            var changedAt = clock.UtcNow;
            if (requiredStatus == "BLOCKED")
            {
                connection.Unblock(company, expected, changedAt);
            }
            else
            {
                if (next is "CONNECTED" or "DECLINED" && company == connection.RequestedByCompanyId)
                    throw new RequestFailure(403, "CONNECTION_RECIPIENT_REQUIRED");
                if (next == "CONNECTED" && connection.Status == ConnectionStatus.PENDING && connection.Version == expected)
                    await EnsureInvitationEligibleAsync(connection, company, token);
                connection.Transition(company, next, expected, changedAt);
            }
            var target = connection.Status;
            if (target == ConnectionStatus.CONNECTED)
                (await messaging.FindByConnectionAsync(company, id, token))?.Reopen(connection);
            if (target is ConnectionStatus.CLOSED or ConnectionStatus.BLOCKED)
            {
                await messaging.CloseByConnectionAsync(id, token);
                await meetings.CancelUpcomingAsync(id, changedAt, token);
            }
            repository.Add(ConnectionHistoryRules.Create(id, before, target, account, null, changedAt));
            await ConnectionEventAsync(connection, before == ConnectionStatus.BLOCKED ? "Unblocked" : target switch { ConnectionStatus.CONNECTED => "Connected", ConnectionStatus.DECLINED => "Declined", ConnectionStatus.BLOCKED => "Blocked", _ => "Closed" }, token);
            return ConnectionView.From(connection, company);
        }, ct));
    }

    public Task IntroductionEventAsync(BusinessIntroduction x, string action, CancellationToken ct) =>
        EventAsync("BusinessIntroduction" + action, "BusinessIntroduction", x.IntroductionId,
            new IntroductionChangedV1(x.IntroductionId, x.Status.ToString()), ct);

    public Task ConnectionEventAsync(Connection x, string action, CancellationToken ct) =>
        EventAsync("Connection" + action, "Connection", x.ConnectionId, new ConnectionChangedV1(x.ConnectionId, x.Status.ToString(), x.Version, x.RequestedByCompanyId), ct);

    private Task EventAsync<T>(string name, string aggregate, Guid id, T payload, CancellationToken ct) =>
        outbox.AddAsync(new OutboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "BizConnect.B2BNetworking." + name + ".v1",
            AggregateType = aggregate,
            AggregateId = id,
            PayloadVersion = 1,
            Payload = JsonSerializer.Serialize(payload),
            OccurredAt = clock.UtcNow,
            Status = OutboxStatus.PENDING
        }, ct);
}
