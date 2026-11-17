using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;

namespace BizConnect.B2BNetworking.UnitTests.Common;

/// <summary>Connections, introductions and their history between companies.</summary>
public sealed class NetworkingStore : INetworkingStore
{
    public readonly List<Connection> Connections = new();
    public readonly List<BusinessIntroduction> Introductions = new();
    public readonly List<ConnectionHistory> History = new();
    public readonly List<ConnectionContext> Contexts = new();

    public Task<BusinessIntroduction?> GetIntroductionAsync(Guid id, CancellationToken ct) => Task.FromResult(Introductions.FirstOrDefault(i => i.IntroductionId == id));
    public void Add(BusinessIntroduction introduction) => Introductions.Add(introduction);
    public Task<Connection?> FindPairAsync(CompanyPair pair, CancellationToken ct) =>
        Task.FromResult(Connections.FirstOrDefault(c => CompanyPairRules.Create(c.CompanyAId, c.CompanyBId) == pair));
    public Task<Connection?> GetConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Connections.FirstOrDefault(c => c.ConnectionId == id && (c.CompanyAId == company || c.CompanyBId == company)));
    public Task<bool> IsCurrentUnblockByAsync(Connection connection, Guid account, CancellationToken ct) => Task.FromResult(false);
    public void Add(Connection connection) => Connections.Add(connection);
    public Task<bool> HasContextAsync(Guid connection, Guid tenant, string source, Guid? reference, CancellationToken ct) =>
        Task.FromResult(Contexts.Any(c => c.ConnectionId == connection && c.TenantId == tenant && c.SourceType.ToString() == source));
    public void Add(ConnectionContext context) => Contexts.Add(context);
    public void Add(ConnectionHistory history) => History.Add(history);
    public Task<IntroductionView?> GetIntroductionViewAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult<IntroductionView?>(null);
    public Task<PagedResult<IntroductionView>> ListIntroductionsAsync(Guid company, string? status, int page, int size, CancellationToken ct) =>
        Task.FromResult(new PagedResult<IntroductionView>([], page, size, 0));
    public Task<ConnectionDetailView?> GetConnectionViewAsync(Guid company, Guid id, int page, int size, CancellationToken ct) => Task.FromResult<ConnectionDetailView?>(null);
    public Task<PagedResult<ConnectionView>> ListConnectionsAsync(Guid company, string? status, int page, int size, CancellationToken ct,
        string? direction = null, string? keyword = null, Guid? tenantId = null, bool messaging = false) => Task.FromResult(new PagedResult<ConnectionView>([], page, size, 0));
}

/// <summary>Company status, association memberships and BUY/SELL posts.</summary>
public sealed class NeedStore : IBusinessNeedStore
{
    public readonly Dictionary<Guid, ProductCategory> Categories = new()
    {
        [TestData.ProductCategoryId] = new ProductCategory { ProductCategoryId = TestData.ProductCategoryId,
            Code = "OTHER_OTHER", Name = "Other", ParentId = TestData.ProductCategoryParentId,
            Parent = new ProductCategory { ProductCategoryId = TestData.ProductCategoryParentId, Code = "OTHER", Name = "Other", SortOrder = 0 } }
    };
    public Task<ProductCategory> SelectableCategoryAsync(Guid? id, CancellationToken ct)
    {
        BizConnect.B2BNetworking.Domain.Rules.ProductCategoryRules.RequireId(id);
        var category = Categories.GetValueOrDefault(id!.Value) ?? throw new RequestFailure(404, "PRODUCT_CATEGORY_NOT_FOUND");
        BizConnect.B2BNetworking.Domain.Rules.ProductCategoryRules.RequireSelectable(category);
        return Task.FromResult(category);
    }
    public BusinessNeedView? Discoverable { get; set; }
    public bool CompanyActive { get; set; } = true;
    public bool ScopesEligible { get; set; } = true;
    public readonly List<BusinessNeed> Needs = new();

    public Task<bool> IsCompanyActiveAsync(Guid companyId, CancellationToken ct) => Task.FromResult(CompanyActive);
    public Task<bool> AreScopesEligibleAsync(Guid companyId, IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) => Task.FromResult(ScopesEligible);
    public Task<BusinessNeed?> GetForMutationAsync(Guid companyId, Guid needId, CancellationToken ct) =>
        Task.FromResult(Needs.FirstOrDefault(n => n.BusinessNeedId == needId && n.CompanyId == companyId));
    public Task<IReadOnlyList<Guid>> ActiveReferencesAsync(Guid companyId, Guid tenantId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);
    public void Add(BusinessNeed need) => Needs.Add(need);
    public void Remove(BusinessNeed need) => Needs.Remove(need);
    public Task ValidateTradeReferencesAsync(BusinessNeedTradeDetails? trade, BusinessNeedTradeDetails? previous, CancellationToken ct) => Task.CompletedTask;
    public Task<PagedResult<BusinessNeedView>> GetMineAsync(GetMyBusinessNeedsQuery query, CancellationToken ct) => Task.FromResult(new PagedResult<BusinessNeedView>([], 1, 20, 0));
    public Task<BusinessNeedView?> GetOwnedAsync(Guid companyId, Guid needId, CancellationToken ct) => Task.FromResult<BusinessNeedView?>(null);
    public Task<PagedResult<BusinessNeedView>> SearchAsync(SearchBusinessNeedsQuery query, Guid callerCompanyId, CancellationToken ct) => Task.FromResult(new PagedResult<BusinessNeedView>(Discoverable is { } view ? [view] : [], query.Page, query.PageSize, Discoverable is null ? 0 : 1));
    public Task<BusinessNeedView?> GetDiscoverableAsync(Guid tenantId, Guid needId, Guid callerCompanyId, CancellationToken ct) => Task.FromResult(Discoverable);
}

/// <summary>Runs every unit of work directly.</summary>
public sealed class UnitOfWork : INetworkingUnitOfWork, IBusinessNeedUnitOfWork, IMeetingUnitOfWork, IMessagingUnitOfWork
{
    public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct) => operation(ct);
}

public sealed class Outbox : IOutboxStore
{
    public readonly List<OutboxMessage> Messages = new();
    public IEnumerable<string> Types => Messages.Select(m => m.EventType);
    public Task AddAsync(OutboxMessage message, CancellationToken ct) { Messages.Add(message); return Task.CompletedTask; }
    public Task<IReadOnlyList<OutboxMessage>> GetPendingAsync(int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<OutboxMessage>>(Messages);
    public Task MarkPublishedAsync(Guid eventId, CancellationToken ct) => Task.CompletedTask;
    public Task MarkFailedAsync(Guid eventId, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Membership benefit quota of the company's package; can be exhausted.</summary>
public sealed class Benefits : IMemberBenefitBoundary, IMemberBenefitReleaseQueue
{
    public bool Allowed { get; set; } = true;
    public int Consumed { get; private set; }
    public MemberBenefitGate Gate => new(this, this);

    public Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct)
    {
        if (Allowed) Consumed++;
        return Task.FromResult(new MemberBenefitResult(Allowed, 10, Consumed, 10 - Consumed, null));
    }
    public Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct) => Task.CompletedTask;
    public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct) => Task.CompletedTask;
    public Task EnqueueAsync(MemberBenefitRequest request, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Conversations; records which connections had their conversation closed.</summary>
public sealed class MessagingStore : IMessagingStore
{
    public readonly List<Conversation> Conversations = new();
    public readonly List<Guid> ClosedConnections = new();
    public readonly List<ConversationHistoryClear> Clears = new();

    public Task<Conversation?> GetConversationAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult(Conversations.FirstOrDefault(c => c.ConversationId == id));
    public Task<ConversationRelationship?> GetRelationshipAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult<ConversationRelationship?>(null);
    public Task<Conversation?> FindByConnectionAsync(Guid company, Guid connection, CancellationToken ct) => Task.FromResult(Conversations.FirstOrDefault(c => c.ConnectionId == connection));
    public void Add(Conversation conversation) => Conversations.Add(conversation);
    public void Add(Message message) { }
    public void Add(MessageAttachment attachment) { }
    public Task<Message?> GetMessageAsync(Guid conversation, Guid message, Guid account, CancellationToken ct) => Task.FromResult<Message?>(null);
    public Task<MessageReceipt?> GetReceiptAsync(Guid message, Guid account, CancellationToken ct) => Task.FromResult<MessageReceipt?>(null);
    public void Add(MessageReceipt receipt) { }
    public Task<PagedResult<MessageView>> ListAsync(Guid conversation, Guid account, int page, int size, CancellationToken ct) => Task.FromResult(new PagedResult<MessageView>([], page, size, 0));
    public Task<bool> IsAttachmentStoredAsync(string objectKey, CancellationToken ct) => Task.FromResult(false);
    public Task<MessageAttachment?> GetAccessibleAttachmentAsync(Guid company, Guid account, Guid id, CancellationToken ct) => Task.FromResult<MessageAttachment?>(null);
    public Task LockConversationAsync(Guid company, Guid conversation, CancellationToken ct) => Task.CompletedTask;
    public Task<ConversationHistoryClear?> GetClearAsync(Guid request, CancellationToken ct) => Task.FromResult(Clears.FirstOrDefault(c => c.RequestId == request));
    public Task<long> LatestSequenceAsync(Guid conversation, CancellationToken ct) => Task.FromResult(0L);
    public void Add(ConversationHistoryClear clear) => Clears.Add(clear);
    public Task CloseByConnectionAsync(Guid connection, CancellationToken ct) { ClosedConnections.Add(connection); return Task.CompletedTask; }
}

/// <summary>Meetings, their participants and the connections they belong to.</summary>
public sealed class MeetingStore : IMeetingStore
{
    public readonly List<Connection> Connections = new();
    public readonly List<Meeting> Meetings = new();
    public readonly List<MeetingParticipant> Participants = new();
    public readonly List<MeetingHistory> History = new();
    public readonly List<Guid> Contexts = new();

    public Task<IReadOnlyList<Guid>> TenantContextsAsync(Guid connection, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>(Contexts);

    public Task<Connection?> ConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Connections.FirstOrDefault(c => c.ConnectionId == id && (c.CompanyAId == company || c.CompanyBId == company)));
    public Task<Meeting?> GetAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult(Meetings.FirstOrDefault(m => m.MeetingId == id));
    public Task<List<MeetingParticipant>> ParticipantsAsync(Guid id, CancellationToken ct) => Task.FromResult(Participants.Where(p => p.MeetingId == id).ToList());
    public void Add(Meeting meeting) => Meetings.Add(meeting);
    public void Add(MeetingParticipant participant) => Participants.Add(participant);
    public void Add(MeetingHistory history) => History.Add(history);
    public Task<MeetingDetailView?> DetailAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult<MeetingDetailView?>(null);
    public Task<PagedResult<MeetingView>> ListAsync(Guid company, string? status, DateTimeOffset? from, DateTimeOffset? to, int page, int size, CancellationToken ct) =>
        Task.FromResult(new PagedResult<MeetingView>([], page, size, 0));
    public Task<PagedResult<MeetingHistoryView>?> HistoryAsync(Guid company, Guid id, int page, int size, CancellationToken ct) => Task.FromResult<PagedResult<MeetingHistoryView>?>(null);
}
