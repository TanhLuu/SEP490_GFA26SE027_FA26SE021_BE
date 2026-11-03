using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using System.Text.Json.Serialization;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;

namespace BizConnect.B2BNetworking.Application.Features.Networking;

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
    Guid FromCompanyId, Guid ToCompanyId, Guid? BusinessNeedId,
    string? Message, string Status, DateTimeOffset CreatedAt, string? FromCompanyName = null, string? ToCompanyName = null)
{
    public static IntroductionView From(BusinessIntroduction x) => new(x.IntroductionId, x.IntroducerType.ToString(),
        x.IntroducerId, x.FromCompanyId, x.ToCompanyId, x.BusinessNeedId, x.Message, x.Status.ToString(), x.CreatedAt);
}
public sealed record ConnectionView(Guid ConnectionId, Guid CompanyAId, Guid CompanyBId,
    Guid RequestedByCompanyId, string Status, DateTimeOffset RequestedAt,
    DateTimeOffset? ConnectedAt, DateTimeOffset? ClosedAt, long Version, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? BlockedByCompanyId = null,
    string? CompanyAName = null, string? CompanyBName = null,
    IReadOnlyList<IndustryView>? PartnerIndustries = null, IReadOnlyList<Guid>? TenantIds = null, string? RequestMessage = null, DateTimeOffset? LastMessageAt = null)
{
    public static ConnectionView From(Connection x, Guid viewer) => ConnectionPrivacy.ForViewer(new(x.ConnectionId, x.CompanyAId, x.CompanyBId,
        x.RequestedByCompanyId, x.Status.ToString(), x.RequestedAt, x.ConnectedAt, x.ClosedAt, x.Version, x.BlockedByCompanyId), viewer);
}
public sealed record ConnectionContextView(Guid ConnectionContextId, Guid ConnectionId, Guid? TenantId,
    string SourceType, Guid? SourceRefId, DateTimeOffset CreatedAt);
public sealed record ConnectionDetailView(ConnectionView Connection, PagedResult<ConnectionContextView> Contexts);
public sealed record InteractionView(Guid EntryId, string Kind, Guid ResourceId, DateTimeOffset OccurredAt,
    string? Status, Guid? TenantId, string? SourceType, Guid? SourceRefId);
public interface INetworkingStore
{
    Task<BusinessIntroduction?> GetIntroductionAsync(Guid id, CancellationToken ct);
    void Add(BusinessIntroduction introduction);
    Task<Connection?> FindPairAsync(CompanyPair pair, CancellationToken ct);
    Task<Connection?> GetConnectionAsync(Guid company, Guid id, CancellationToken ct);
    Task<bool> IsCurrentUnblockByAsync(Connection connection, Guid account, CancellationToken ct);
    void Add(Connection connection);
    Task<bool> HasContextAsync(Guid connection, Guid tenant, string source, Guid? reference, CancellationToken ct);
    void Add(ConnectionContext context);
    void Add(ConnectionHistory history);
    Task<IntroductionView?> GetIntroductionViewAsync(Guid company, Guid id, CancellationToken ct);
    Task<PagedResult<IntroductionView>> ListIntroductionsAsync(Guid company, string? status, int page, int size, CancellationToken ct);
    Task<ConnectionDetailView?> GetConnectionViewAsync(Guid company, Guid id, int page, int size, CancellationToken ct);
    Task<PagedResult<ConnectionView>> ListConnectionsAsync(Guid company, string? status, int page, int size, CancellationToken ct, string? direction = null, string? keyword = null, Guid? tenantId = null, bool messaging = false);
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
public sealed record ConnectionChangedV1(Guid ConnectionId, string Status, long Version, Guid RequestedByCompanyId = default);

