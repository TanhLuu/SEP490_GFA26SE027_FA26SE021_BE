using BizConnect.B2BNetworking.Domain.Enums;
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
    public Task<ConnectionContext?> InvitationSourceAsync(Connection connection, CancellationToken ct) =>
        Task.FromResult(Contexts.Where(x => x.ConnectionId == connection.ConnectionId && x.CreatedAt >= connection.RequestedAt)
            .OrderBy(x => x.CreatedAt).FirstOrDefault());
    public void Add(Connection connection) => Connections.Add(connection);
    public Task<bool> HasContextAsync(Guid connection, Guid tenant, string source, Guid? reference, CancellationToken ct) =>
        Task.FromResult(Contexts.Any(c => c.ConnectionId == connection && c.TenantId == tenant && c.SourceType.ToString() == source));
    public void Add(ConnectionContext context) => Contexts.Add(context);
    public void Add(ConnectionHistory history) => History.Add(history);
    private IEnumerable<BusinessIntroduction> IntroductionsOf(Guid company) =>
        Introductions.Where(i => i.FromCompanyId == company || i.ToCompanyId == company || i.IntroducerId == company);
    public Task<IntroductionView?> GetIntroductionViewAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(IntroductionsOf(company).Where(i => i.IntroductionId == id).Select(IntroductionView.From).FirstOrDefault());
    public Task<PagedResult<IntroductionView>> ListIntroductionsAsync(Guid company, string? status, int page, int size, CancellationToken ct)
    {
        var rows = IntroductionsOf(company).Where(i => status is null || i.Status.ToString() == status).Select(IntroductionView.From).ToList();
        return Task.FromResult(new PagedResult<IntroductionView>(rows, page, size, rows.Count));
    }
    public Task<ConnectionDetailView?> GetConnectionViewAsync(Guid company, Guid id, int page, int size, CancellationToken ct) =>
        Task.FromResult(Connections.Where(c => c.ConnectionId == id && (c.CompanyAId == company || c.CompanyBId == company))
            .Select(c => new ConnectionDetailView(ConnectionView.From(c, company), new PagedResult<ConnectionContextView>([], page, size, 0))).FirstOrDefault());
    /// <summary>Filters of the last connection list (status, direction, keyword, tenant, messaging).</summary>
    public (string? Status, string? Direction, string? Keyword, Guid? Tenant, bool Messaging)? LastConnectionFilter;
    public Task<PagedResult<ConnectionView>> ListConnectionsAsync(Guid company, string? status, int page, int size, CancellationToken ct,
        string? direction = null, string? keyword = null, Guid? tenantId = null, bool messaging = false)
    {
        LastConnectionFilter = (status, direction, keyword, tenantId, messaging);
        var rows = Connections.Where(c => (c.CompanyAId == company || c.CompanyBId == company) && (status is null || c.Status.ToString() == status))
            .Select(c => ConnectionView.From(c, company)).ToList();
        return Task.FromResult(new PagedResult<ConnectionView>(rows, page, size, rows.Count));
    }
}

/// <summary>Company status, association memberships and BUY/SELL posts.</summary>
public sealed class NeedStore : IBusinessNeedStore
{
    public readonly Dictionary<Guid, ProductCategory> Categories = new()
    {
        [TestData.ProductCategoryId] = new ProductCategory { ProductCategoryId = TestData.ProductCategoryId,
            Code = "FOOD_COFFEE", Name = "Cà phê", ParentId = TestData.ProductCategoryParentId,
            Parent = new ProductCategory { ProductCategoryId = TestData.ProductCategoryParentId, Code = "FOOD", Name = "Nông sản và thực phẩm", SortOrder = 10 } }
    };
    public Task<ProductCategory> SelectableCategoryAsync(Guid? id, CancellationToken ct)
    {
        BizConnect.B2BNetworking.Domain.Rules.ProductCategoryRules.RequireId(id);
        var category = Categories.GetValueOrDefault(id!.Value) ?? throw new RequestFailure(404, "PRODUCT_CATEGORY_NOT_FOUND");
        BizConnect.B2BNetworking.Domain.Rules.ProductCategoryRules.RequireSelectable(category);
        return Task.FromResult(category);
    }
    public BusinessNeedView? Discoverable { get; set; }
    public Guid? InactiveCompanyId { get; set; }
    public bool CompanyActive { get; set; } = true;
    public bool ScopesEligible { get; set; } = true;
    public readonly List<BusinessNeed> Needs = new();

    public Task<bool> IsCompanyActiveAsync(Guid companyId, CancellationToken ct) => Task.FromResult(CompanyActive && companyId != InactiveCompanyId);
    public Task<bool> AreScopesEligibleAsync(Guid companyId, IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) => Task.FromResult(ScopesEligible);
    public Task<BusinessNeed?> GetForMutationAsync(Guid companyId, Guid needId, CancellationToken ct) =>
        Task.FromResult(Needs.FirstOrDefault(n => n.BusinessNeedId == needId && n.CompanyId == companyId));
    public Task<IReadOnlyList<Guid>> ActiveReferencesAsync(Guid companyId, Guid tenantId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);
    public void Add(BusinessNeed need) => Needs.Add(need);
    public void Remove(BusinessNeed need) => Needs.Remove(need);
    public Task ValidateTradeReferencesAsync(BusinessNeedTradeDetails? trade, BusinessNeedTradeDetails? previous, CancellationToken ct) => Task.CompletedTask;
    public GetMyBusinessNeedsQuery? LastMine { get; private set; }
    public Task<PagedResult<BusinessNeedView>> GetMineAsync(GetMyBusinessNeedsQuery query, CancellationToken ct)
    {
        LastMine = query;
        var rows = Needs.Where(n => n.CompanyId == query.CompanyId && (query.Status is null || n.Status.ToString() == query.Status))
            .Select(n => BusinessNeedView.From(n, TestData.T0)).ToList();
        return Task.FromResult(new PagedResult<BusinessNeedView>(rows, query.Page, query.PageSize, rows.Count));
    }
    public Task<BusinessNeedView?> GetOwnedAsync(Guid companyId, Guid needId, CancellationToken ct) =>
        Task.FromResult(Needs.Where(n => n.CompanyId == companyId && n.BusinessNeedId == needId).Select(n => BusinessNeedView.From(n, TestData.T0)).FirstOrDefault());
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
    public readonly List<MemberBenefitRequest> Released = new();
    public MemberBenefitGate Gate => new(this, this);

    public Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct)
    {
        if (Allowed) Consumed++;
        return Task.FromResult(new MemberBenefitResult(Allowed, 10, Consumed, 10 - Consumed, null));
    }
    public Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct) { Released.Add(request); return Task.CompletedTask; }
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
    public readonly List<Message> Messages = new();
    public readonly List<MessageReceipt> Receipts = new();
    public readonly List<MessageAttachment> Attachments = new();
    /// <summary>Status of the connection behind every conversation.</summary>
    public BizConnect.B2BNetworking.Domain.Enums.ConnectionStatus ConnectionStatus { get; set; } = BizConnect.B2BNetworking.Domain.Enums.ConnectionStatus.CONNECTED;

    public Task<ConversationRelationship?> GetRelationshipAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Conversations.Where(c => c.ConversationId == id).Select(c => new ConversationRelationship(c, c.CompanyAId, c.CompanyBId, ConnectionStatus)).FirstOrDefault());
    public Task<Conversation?> FindByConnectionAsync(Guid company, Guid connection, CancellationToken ct) => Task.FromResult(Conversations.FirstOrDefault(c => c.ConnectionId == connection));
    public void Add(Conversation conversation) => Conversations.Add(conversation);
    public void Add(Message message) => Messages.Add(message);
    public void Add(MessageAttachment attachment) => Attachments.Add(attachment);
    public Task<Message?> GetMessageAsync(Guid conversation, Guid message, Guid account, CancellationToken ct) =>
        Task.FromResult(Messages.FirstOrDefault(m => m.ConversationId == conversation && m.MessageId == message));
    public Task<MessageReceipt?> GetReceiptAsync(Guid message, Guid account, CancellationToken ct) =>
        Task.FromResult(Receipts.FirstOrDefault(r => r.MessageId == message && r.RecipientAccountId == account));
    public void Add(MessageReceipt receipt) => Receipts.Add(receipt);
    public Task<PagedResult<MessageView>> ListAsync(Guid conversation, Guid account, int page, int size, CancellationToken ct)
    {
        var rows = Messages.Where(m => m.ConversationId == conversation).Select(m => MessageView.From(m, [])).ToList();
        return Task.FromResult(new PagedResult<MessageView>(rows, page, size, rows.Count));
    }
    public Task<bool> IsAttachmentStoredAsync(string objectKey, CancellationToken ct) => Task.FromResult(Attachments.Any(a => a.ObjectKey == objectKey));
    public Task<MessageAttachment?> GetAccessibleAttachmentAsync(Guid company, Guid account, Guid id, CancellationToken ct) =>
        Task.FromResult(Attachments.FirstOrDefault(a => a.MessageAttachmentId == id));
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
    public Task<Meeting?> ByRequestAsync(Guid account, Guid key, CancellationToken ct) =>
        Task.FromResult(Meetings.SingleOrDefault(m => m.CreatedByAccountId == account && m.ClientRequestId == key));
    public Task<List<Meeting>> UpcomingAsync(Guid connection, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(Meetings.Where(m => m.ConnectionId == connection && m.StartsAt > now &&
            (m.Status == MeetingStatus.PROPOSED || m.Status == MeetingStatus.CONFIRMED)).ToList());

    public Task<Connection?> ConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Connections.FirstOrDefault(c => c.ConnectionId == id && (c.CompanyAId == company || c.CompanyBId == company)));
    public Task<Meeting?> GetAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult(Meetings.FirstOrDefault(m => m.MeetingId == id));
    public Task<List<MeetingParticipant>> ParticipantsAsync(Guid id, CancellationToken ct) => Task.FromResult(Participants.Where(p => p.MeetingId == id).ToList());
    public void Add(Meeting meeting) => Meetings.Add(meeting);
    public void Add(MeetingParticipant participant) => Participants.Add(participant);
    public void Add(MeetingHistory history) => History.Add(history);
    public Task<MeetingDetailView?> DetailAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Meetings.Where(m => m.MeetingId == id).Select(m => new MeetingDetailView(MeetingView.From(m), [])).FirstOrDefault());
    public Task<PagedResult<MeetingView>> ListAsync(Guid company, string? status, DateTimeOffset? from, DateTimeOffset? to, int page, int size, CancellationToken ct, string? view = null, Guid? account = null) =>
        Task.FromResult(new PagedResult<MeetingView>([], page, size, 0));
    public Task<PagedResult<MeetingHistoryView>?> HistoryAsync(Guid company, Guid id, int page, int size, CancellationToken ct) =>
        Task.FromResult(Meetings.Any(m => m.MeetingId == id) ? new PagedResult<MeetingHistoryView>([], page, size, History.Count(h => h.MeetingId == id)) : null);
}
