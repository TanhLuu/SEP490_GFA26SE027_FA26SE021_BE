using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Networking;

public sealed record SendBusinessIntroductionCommand(Guid CompanyId, Guid TenantId, Guid FromCompanyId, Guid ToCompanyId,
    Guid? BusinessNeedId = null, string? Message = null) : IRequest<IntroductionView>;
public sealed record AcceptBusinessIntroductionCommand(Guid CompanyId, Guid IntroductionId) : IRequest<IntroductionView>;
public sealed record DeclineBusinessIntroductionCommand(Guid CompanyId, Guid IntroductionId) : IRequest<IntroductionView>;
public sealed record RequestConnectionCommand(Guid CompanyId, Guid TargetCompanyId, Guid TenantId,
    string SourceType, Guid? SourceRefId = null, string? Reason = null) : IRequest<ConnectionView>;
public sealed record AcceptConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion) : IRequest<ConnectionView>;
public sealed record DeclineConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion) : IRequest<ConnectionView>;
public sealed record CloseConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion) : IRequest<ConnectionView>;
public sealed record BlockConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion) : IRequest<ConnectionView>;
public sealed record WithdrawConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion) : IRequest<ConnectionView>;
public sealed record UnblockConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion) : IRequest<ConnectionView>;
public sealed record NetworkingOptions(int RetryCooldownSeconds = 86400);

public sealed class NetworkingMutations(ICurrentActor actor,
    IMemberReferralFeatureGate feature, IEventConnectionVerifier events,
    IBusinessNeedRepository needs, INetworkingRepository repository, ConnectionContextValidator contexts,
    INetworkingUnitOfWork unitOfWork, IOutboxRepository outbox, IClock clock,
    Messaging.IMessagingRepository messaging, MembershipBenefits.MemberBenefitGate benefits, NetworkingOptions? options = null)
{
    public async Task<IntroductionView> BusinessAsync(SendBusinessIntroductionCommand r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        if (r.TenantId == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        await feature.RequireEnabledAsync(r.TenantId, r.CompanyId, ct); // Resolve external entitlement before transaction.
        return await SendAsync("BUSINESS", r.CompanyId, r.TenantId, r.FromCompanyId, r.ToCompanyId,
            r.BusinessNeedId, r.Message, ct);
    }
    private Task<IntroductionView> SendAsync(string type, Guid introducer, Guid tenant, Guid from, Guid to,
        Guid? need, string? message, CancellationToken ct) =>
        NetworkingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var introduction = BusinessIntroduction.Send(type, introducer, from, to, need, message, clock.UtcNow);
            await contexts.RequirePairAsync(tenant, from, to, null, token);
            if (type == "BUSINESS")
            {
                if (!await contexts.EligibleAsync(tenant, introducer, token))
                    throw new RequestFailure(403, "ELIGIBLE_INTRODUCER_REQUIRED");
                await contexts.IntroductionObjectsAsync(tenant, introducer, from, need, token, requireOwnerInPair: false);
            }
            await contexts.IntroductionObjectsAsync(tenant, from, to, need, token);
            repository.Add(introduction);
            await IntroductionEventAsync(introduction, "Sent", token);
            return IntroductionView.From(introduction);
        }, ct));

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
    public Task<ConnectionView> RequestAsync(RequestConnectionCommand r, CancellationToken ct) =>
        NetworkingExecution.RunAsync(async () =>
        {
            var account = NetworkingExecution.Owner(actor, r.CompanyId);
            var pair = CompanyPair.Create(r.CompanyId, r.TargetCompanyId);
            NetworkingPolicy.Context(r.TenantId, r.SourceType, r.SourceRefId);
            var reason = NetworkingPolicy.OptionalText(r.Reason);
            EventContextProof? proof = null;
            if (r.SourceType == "EVENT")
                proof = await events.VerifyAsync(r.SourceRefId!.Value, r.TenantId, r.CompanyId, r.TargetCompanyId, ct);
            var candidate = Connection.Request(r.CompanyId, r.TargetCompanyId, clock.UtcNow);
            var existing = await repository.FindPairAsync(pair, ct);
            var previousVersion = existing?.Version;
            var retry = existing?.Status is ConnectionStatus.DECLINED or ConnectionStatus.CLOSED or ConnectionStatus.CANCELLED;
            var reservations = existing is null || retry
                ? new[] { MembershipBenefits.MemberBenefitGate.Reservation(r.TenantId, r.CompanyId, "B2B_CONNECTION_REQUEST",
                    "connection:" + candidate.ConnectionId.ToString("N"), candidate.ConnectionId.ToString("N")) } : [];
            return await benefits.ExecuteAsync(reservations, () => unitOfWork.ExecuteAsync(async token =>
            {
                await contexts.ValidateAsync(r.TenantId, r.CompanyId, r.TargetCompanyId, r.SourceType, r.SourceRefId, proof, token);
                var connection = await repository.FindPairAsync(pair, token);
                if (connection is not null)
                {
                    ConnectionPrivacy.RequireAvailableTo(connection, r.CompanyId);
                    if (retry)
                    {
                        if (connection.Version != previousVersion) throw new RequestFailure(409, "CONNECTION_VERSION_CONFLICT");
                        var before = connection.Status;
                        var cooldown = await repository.IsCurrentUnblockByAsync(connection, account, token)
                            ? TimeSpan.Zero : TimeSpan.FromSeconds((options ?? new()).RetryCooldownSeconds);
                        var requestedAt = clock.UtcNow;
                        connection.RequestAgain(r.CompanyId, requestedAt, cooldown);
                        repository.Add(ConnectionHistory.Create(connection.ConnectionId, before, ConnectionStatus.PENDING, account, reason, requestedAt));
                        await ConnectionEventAsync(connection, "Requested", token);
                    }
                    else connection.RequireReusable();
                    if (!retry && connection.Status == ConnectionStatus.PENDING) throw new RequestFailure(409, "CONNECTION_PAIR_ALREADY_PENDING");
                    if (!await repository.HasContextAsync(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, token))
                        repository.Add(ConnectionContext.Create(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, clock.UtcNow));
                    return ConnectionView.From(connection, r.CompanyId); // No lifecycle/version/history reset for provenance.
                }
                connection = candidate;
                repository.Add(connection);
                repository.Add(ConnectionContext.Create(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, clock.UtcNow));
                repository.Add(ConnectionHistory.Create(connection.ConnectionId, null, ConnectionStatus.PENDING, account, reason, clock.UtcNow));
                await ConnectionEventAsync(connection, "Requested", token);
                return ConnectionView.From(connection, r.CompanyId);
            }, ct), ct, result => result.ConnectionId == candidate.ConnectionId || retry && result.Status == "PENDING" && result.Version == previousVersion + 1);
        });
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
                connection.Transition(company, next, expected, changedAt);
            }
            var target = connection.Status;
            if (target == ConnectionStatus.CONNECTED)
                (await messaging.FindByConnectionAsync(company, id, token))?.Reopen(connection);
            if (target is ConnectionStatus.CLOSED or ConnectionStatus.BLOCKED) await messaging.CloseByConnectionAsync(id, token);
            repository.Add(ConnectionHistory.Create(id, before, target, account, null, changedAt));
            await ConnectionEventAsync(connection, before == ConnectionStatus.BLOCKED ? "Unblocked" : target switch { ConnectionStatus.CONNECTED => "Connected", ConnectionStatus.DECLINED => "Declined", ConnectionStatus.BLOCKED => "Blocked", _ => "Closed" }, token);
            return ConnectionView.From(connection, company);
        }, ct));
    }
    private Task IntroductionEventAsync(BusinessIntroduction x, string action, CancellationToken ct) =>
        EventAsync("BusinessIntroduction" + action, "BusinessIntroduction", x.IntroductionId,
            new IntroductionChangedV1(x.IntroductionId, x.Status.ToString()), ct);
    private Task ConnectionEventAsync(Connection x, string action, CancellationToken ct) =>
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
