using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.BusinessNeeds;

namespace BizConnect.B2BNetworking.Application.Networking;

public interface IAssociationIntroductionAccess { Guid RequireManager(Guid tenant); }
public sealed class AssociationIntroductionAccess(ICurrentActor actor) : IAssociationIntroductionAccess
{
    public Guid RequireManager(Guid tenant)
    {
        if (actor.AccountId is null || actor.AccountId == Guid.Empty) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (tenant == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        if (actor.ScopeType != "TENANT" || actor.TenantId != tenant || actor.Role == "BUSINESS_OWNER")
            throw new RequestFailure(403, "ASSOCIATION_TENANT_ACTOR_REQUIRED");
        if (actor.Role is not ("ASSOCIATION_ADMIN" or "CUSTOM") || !actor.Permissions.Contains("B2B_INTRODUCTION_MANAGE"))
            throw new RequestFailure(403, "B2B_PERMISSION_REQUIRED");
        return actor.AccountId.Value;
    }
}
public interface IMemberReferralFeatureGate { Task RequireEnabledAsync(Guid tenant, Guid company, CancellationToken ct); }
public sealed class DeferredMemberReferralFeatureGate : IMemberReferralFeatureGate
{
    public Task RequireEnabledAsync(Guid tenant, Guid company, CancellationToken ct) =>
        throw new RequestFailure(503, "MEMBER_REFERRAL_FEATURE_GATE_DEPENDENCY");
}
public sealed record EventContextProof(Guid EventId, Guid TenantId, CompanyPair Pair, bool AllowsCrossAssociation);
public interface IEventConnectionVerifier
{
    Task<EventContextProof> VerifyAsync(Guid eventId, Guid tenant, Guid requester, Guid target, CancellationToken ct);
}
public sealed class DeferredEventConnectionVerifier : IEventConnectionVerifier
{
    public Task<EventContextProof> VerifyAsync(Guid eventId, Guid tenant, Guid requester, Guid target, CancellationToken ct) =>
        throw new RequestFailure(503, "EVENT_CONNECTION_CONTEXT_VERIFICATION_DEFERRED");
}
public interface INetworkingUnitOfWork { Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct); }
public sealed record IntroductionView(Guid IntroductionId, string IntroducerType, Guid? IntroducerId,
    Guid FromCompanyId, Guid ToCompanyId, Guid? BusinessNeedId, Guid? TradeOpportunityId,
    string? Message, string Status, DateTimeOffset CreatedAt)
{
    public static IntroductionView From(BusinessIntroduction x) => new(x.IntroductionId, x.IntroducerType,
        x.IntroducerId, x.FromCompanyId, x.ToCompanyId, x.BusinessNeedId, x.TradeOpportunityId, x.Message, x.Status, x.CreatedAt);
}
public sealed record ConnectionView(Guid ConnectionId, Guid CompanyAId, Guid CompanyBId,
    Guid RequestedByCompanyId, string Status, DateTimeOffset RequestedAt,
    DateTimeOffset? ConnectedAt, DateTimeOffset? ClosedAt, long Version)
{
    public static ConnectionView From(Connection x) => new(x.ConnectionId, x.CompanyAId, x.CompanyBId,
        x.RequestedByCompanyId, x.Status, x.RequestedAt, x.ConnectedAt, x.ClosedAt, x.Version);
}
public sealed record ConnectionContextView(Guid ConnectionContextId, Guid ConnectionId, Guid? TenantId,
    string SourceType, Guid? SourceRefId, DateTimeOffset CreatedAt);
public sealed record ConnectionDetailView(ConnectionView Connection, PagedResult<ConnectionContextView> Contexts);
public sealed record ConnectionHistoryView(Guid ConnectionHistoryId, Guid ConnectionId, string? FromStatus,
    string ToStatus, Guid? ChangedByAccountId, string? Reason, DateTimeOffset OccurredAt);
public sealed record InteractionView(Guid EntryId, string Kind, Guid ResourceId, DateTimeOffset OccurredAt,
    string? Status, Guid? TenantId, string? SourceType, Guid? SourceRefId);
public interface INetworkingRepository
{
    Task<BusinessIntroduction?> GetIntroductionAsync(Guid id, CancellationToken ct);
    void Add(BusinessIntroduction introduction);
    Task<Connection?> FindPairAsync(CompanyPair pair, CancellationToken ct);
    Task<Connection?> GetConnectionAsync(Guid company, Guid id, CancellationToken ct);
    void Add(Connection connection);
    Task<bool> HasContextAsync(Guid connection, Guid tenant, string source, Guid? reference, CancellationToken ct);
    void Add(ConnectionContext context);
    void Add(ConnectionHistory history);
    Task<IntroductionView?> GetIntroductionViewAsync(Guid company, Guid id, CancellationToken ct);
    Task<PagedResult<IntroductionView>> ListSentIntroductionsAsync(Guid tenant, string? status, int page, int size, CancellationToken ct);
    Task<PagedResult<IntroductionView>> ListIntroductionsAsync(Guid company, string? status, int page, int size, CancellationToken ct);
    Task<ConnectionDetailView?> GetConnectionViewAsync(Guid company, Guid id, int page, int size, CancellationToken ct);
    Task<PagedResult<ConnectionView>> ListConnectionsAsync(Guid company, string? status, int page, int size, CancellationToken ct);
    Task<PagedResult<ConnectionHistoryView>?> HistoryAsync(Guid company, Guid id, int page, int size, CancellationToken ct);
    Task<PagedResult<InteractionView>> InteractionsAsync(Guid company, int page, int size, CancellationToken ct);
}
public static class NetworkingExecution
{
    public static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (NetworkingRuleViolation e) { throw new RequestFailure(e.Conflict ? 409 : 400, e.Message); }
    }
    public static Guid Owner(ICurrentActor actor, Guid company) => BusinessNeedAuthorization.RequireCompanyOwner(actor, company);
}
public sealed record IntroductionChangedV1(Guid IntroductionId, string Status);
public sealed record ConnectionChangedV1(Guid ConnectionId, string Status, long Version);

