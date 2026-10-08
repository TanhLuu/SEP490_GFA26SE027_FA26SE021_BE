using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Opportunities;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Networking;

public sealed record SendAssociationIntroductionCommand(Guid TenantId, Guid FromCompanyId, Guid ToCompanyId,
    Guid? BusinessNeedId = null, Guid? TradeOpportunityId = null, string? Message = null) : IRequest<IntroductionView>;
public sealed record SendBusinessIntroductionCommand(Guid CompanyId, Guid TenantId, Guid FromCompanyId, Guid ToCompanyId,
    Guid? BusinessNeedId = null, Guid? TradeOpportunityId = null, string? Message = null) : IRequest<IntroductionView>;
public sealed record AcceptBusinessIntroductionCommand(Guid CompanyId, Guid IntroductionId) : IRequest<IntroductionView>;
public sealed record DeclineBusinessIntroductionCommand(Guid CompanyId, Guid IntroductionId) : IRequest<IntroductionView>;
public sealed record RequestConnectionCommand(Guid CompanyId, Guid TargetCompanyId, Guid TenantId,
    string SourceType, Guid? SourceRefId = null, string? Reason = null) : IRequest<ConnectionView>;
public sealed record AcceptConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion, string? Reason = null) : IRequest<ConnectionView>;
public sealed record DeclineConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion, string? Reason = null) : IRequest<ConnectionView>;
public sealed record CloseConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion, string? Reason = null) : IRequest<ConnectionView>;
public sealed record BlockConnectionCommand(Guid CompanyId, Guid ConnectionId, long ExpectedVersion, string? Reason = null) : IRequest<ConnectionView>;

public sealed class NetworkingMutations(ICurrentActor actor, IAssociationIntroductionAccess association,
    IMemberReferralFeatureGate feature, IEventConnectionVerifier events, IOpportunityRepository opportunities,
    IBusinessNeedRepository needs, INetworkingRepository repository, ConnectionContextValidator contexts,
    INetworkingUnitOfWork unitOfWork, IOutboxRepository outbox, IClock clock,
    Messaging.IMessagingRepository messaging)
{
    public Task<IntroductionView> AssociationAsync(SendAssociationIntroductionCommand r, CancellationToken ct)
    {
        association.RequireManager(r.TenantId);
        return SendAsync("ASSOCIATION", r.TenantId, r.TenantId, r.FromCompanyId, r.ToCompanyId,
            r.BusinessNeedId, r.TradeOpportunityId, r.Message, ct);
    }
    public async Task<IntroductionView> BusinessAsync(SendBusinessIntroductionCommand r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        if (r.TenantId == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        await feature.RequireEnabledAsync(r.TenantId, r.CompanyId, ct); // Resolve external entitlement before transaction.
        return await SendAsync("BUSINESS", r.CompanyId, r.TenantId, r.FromCompanyId, r.ToCompanyId,
            r.BusinessNeedId, r.TradeOpportunityId, r.Message, ct);
    }
    private Task<IntroductionView> SendAsync(string type, Guid introducer, Guid tenant, Guid from, Guid to,
        Guid? need, Guid? opportunity, string? message, CancellationToken ct) =>
        NetworkingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var introduction = BusinessIntroduction.Send(type, introducer, from, to, need, opportunity, message, clock.UtcNow);
            await contexts.RequirePairAsync(tenant, from, to, null, token);
            if (type == "BUSINESS")
            {
                if (!await opportunities.EligibleAsync(tenant, introducer, token))
                    throw new RequestFailure(403, "ELIGIBLE_INTRODUCER_REQUIRED");
                await contexts.IntroductionObjectsAsync(tenant, introducer, from, need, opportunity, token, requireOwnerInPair: false);
            }
            await contexts.IntroductionObjectsAsync(tenant, from, to, need, opportunity, token);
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
            return await unitOfWork.ExecuteAsync(async token =>
            {
                await contexts.ValidateAsync(r.TenantId, r.CompanyId, r.TargetCompanyId, r.SourceType, r.SourceRefId, proof, token);
                var connection = await repository.FindPairAsync(pair, token);
                if (connection is not null)
                {
                    connection.RequireReusable();
                    if (connection.Status == "PENDING") throw new RequestFailure(409, "CONNECTION_PAIR_ALREADY_PENDING");
                    if (!await repository.HasContextAsync(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, token))
                        repository.Add(ConnectionContext.Create(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, clock.UtcNow));
                    return ConnectionView.From(connection); // No lifecycle/version/history reset for provenance.
                }
                connection = Connection.Request(r.CompanyId, r.TargetCompanyId, clock.UtcNow);
                repository.Add(connection);
                repository.Add(ConnectionContext.Create(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, clock.UtcNow));
                repository.Add(ConnectionHistory.Create(connection.ConnectionId, null, "PENDING", account, reason, clock.UtcNow));
                await ConnectionEventAsync(connection, "Requested", token);
                return ConnectionView.From(connection);
            }, ct);
        });
    public Task<ConnectionView> TransitionAsync(Guid company, Guid id, string next, long expected, string? reason, CancellationToken ct)
    {
        var account = NetworkingExecution.Owner(actor, company);
        return NetworkingExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var connection = await repository.GetConnectionAsync(company, id, token) ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
            if (!await needs.IsCompanyActiveAsync(company, token)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
            if (next is "CONNECTED" or "DECLINED" && company == connection.RequestedByCompanyId)
                throw new RequestFailure(403, "CONNECTION_RECIPIENT_REQUIRED");
            var cleaned = NetworkingPolicy.OptionalText(reason);
            var before = connection.Status;
            connection.Transition(company, next, expected, clock.UtcNow);
            if (next is "CLOSED" or "BLOCKED") await messaging.CloseByConnectionAsync(id, token);
            repository.Add(ConnectionHistory.Create(id, before, next, account, cleaned, clock.UtcNow));
            await ConnectionEventAsync(connection, next switch { "CONNECTED" => "Connected", "DECLINED" => "Declined", "BLOCKED" => "Blocked", _ => "Closed" }, token);
            return ConnectionView.From(connection);
        }, ct));
    }
    private Task IntroductionEventAsync(BusinessIntroduction x, string action, CancellationToken ct) =>
        EventAsync("BusinessIntroduction" + action, "BusinessIntroduction", x.IntroductionId,
            new IntroductionChangedV1(x.IntroductionId, x.Status), ct);
    private Task ConnectionEventAsync(Connection x, string action, CancellationToken ct) =>
        EventAsync("Connection" + action, "Connection", x.ConnectionId, new ConnectionChangedV1(x.ConnectionId, x.Status, x.Version), ct);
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
            Status = "PENDING"
        }, ct);
}
