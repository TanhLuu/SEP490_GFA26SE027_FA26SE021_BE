using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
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

    public Task<BusinessIntroduction?> GetIntroductionAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Introductions.FirstOrDefault(i => i.IntroductionId == id));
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
    public Task<PagedResult<ConnectionView>> ListConnectionsAsync(Guid company, string? status, int page, int size, CancellationToken ct,
        string? direction = null, string? keyword = null, Guid? tenantId = null, bool messaging = false, Guid? account = null)
    {
        var rows = Connections.Where(c => (c.CompanyAId == company || c.CompanyBId == company) && (status is null || c.Status.ToString() == status))
            .Select(c => ConnectionView.From(c, company)).ToList();
        return Task.FromResult(new PagedResult<ConnectionView>(rows, page, size, rows.Count));
    }
}

/// <summary>
/// Company status, association memberships, categories, measurement units and BUY/SELL posts. Visibility
/// scoping mirrors the persistence contract so GetBusinessNeed/SearchBusinessNeeds and context validation
/// can be tested through the real handlers.
/// </summary>
public sealed class NeedStore : IBusinessNeedStore
{
    public readonly Dictionary<Guid, ProductCategory> Categories = new()
    {
        [TestData.ProductCategoryId] = new ProductCategory { ProductCategoryId = TestData.ProductCategoryId,
            Code = "FOOD_COFFEE", Name = "Cà phê", ParentId = TestData.ProductCategoryParentId,
            Parent = new ProductCategory { ProductCategoryId = TestData.ProductCategoryParentId, Code = "FOOD", Name = "Nông sản và thực phẩm", SortOrder = 10 } }
    };
    public readonly Dictionary<Guid, MeasurementUnit> Units = new();

    public Task<ProductCategory> SelectableCategoryAsync(Guid? id, CancellationToken ct)
    {
        ProductCategoryRules.RequireId(id);
        var category = Categories.GetValueOrDefault(id!.Value) ?? throw new RequestFailure(404, "PRODUCT_CATEGORY_NOT_FOUND");
        ProductCategoryRules.RequireSelectable(category);
        return Task.FromResult(category);
    }
    public BusinessNeedView? Discoverable { get; set; }
    public Guid? InactiveCompanyId { get; set; }
    public bool CompanyActive { get; set; } = true;
    public bool ScopesEligible { get; set; } = true;
    public readonly List<BusinessNeed> Needs = new();
    public readonly List<Guid> ActiveReferenceIds = [];

    public Task<bool> IsCompanyActiveAsync(Guid companyId, CancellationToken ct) => Task.FromResult(CompanyActive && companyId != InactiveCompanyId);
    public Task<bool> AreScopesEligibleAsync(Guid companyId, IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) => Task.FromResult(ScopesEligible);
    public Task<BusinessNeed?> GetForMutationAsync(Guid companyId, Guid needId, CancellationToken ct) =>
        Task.FromResult(Needs.FirstOrDefault(n => n.BusinessNeedId == needId && n.CompanyId == companyId));
    public Task<IReadOnlyList<Guid>> ActiveReferencesAsync(Guid companyId, Guid tenantId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Guid>>(ActiveReferenceIds);
    public void Add(BusinessNeed need) => Needs.Add(need);
    public void Remove(BusinessNeed need) => Needs.Remove(need);

    public Task ValidateTradeReferencesAsync(BusinessNeedTradeDetails? trade, BusinessNeedTradeDetails? previous, CancellationToken ct)
    {
        if (trade?.UnitId is not { } id) return Task.CompletedTask;
        var unit = Units.GetValueOrDefault(id) ?? throw new RequestFailure(400, "MEASUREMENT_UNIT_NOT_FOUND");
        if (!unit.IsActive && previous?.UnitId != id) throw new RequestFailure(409, "MEASUREMENT_UNIT_INACTIVE");
        if (trade.PackContentUnitId is not { } content) return Task.CompletedTask;
        var contentUnit = Units.GetValueOrDefault(content) ?? throw new RequestFailure(400, "MEASUREMENT_UNIT_NOT_FOUND");
        if (!contentUnit.IsActive && previous?.PackContentUnitId != content) throw new RequestFailure(409, "MEASUREMENT_UNIT_INACTIVE");
        if (unit.BaseUnitId is not null || Units.Values.Any(x => x.BaseUnitId == id))
            throw new RequestFailure(400, "NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT");
        return Task.CompletedTask;
    }

    public Task<PagedResult<BusinessNeedView>> GetMineAsync(GetMyBusinessNeedsQuery query, CancellationToken ct)
    {
        var rows = Needs.Where(n => n.CompanyId == query.CompanyId && (query.Status is null || n.Status.ToString() == query.Status))
            .Select(n => BusinessNeedView.From(n, TestData.T0)).ToList();
        return Task.FromResult(new PagedResult<BusinessNeedView>(rows, query.Page, query.PageSize, rows.Count));
    }
    public Task<BusinessNeedView?> GetOwnedAsync(Guid companyId, Guid needId, CancellationToken ct) =>
        Task.FromResult(Needs.Where(n => n.CompanyId == companyId && n.BusinessNeedId == needId).Select(n => BusinessNeedView.From(n, TestData.T0)).FirstOrDefault());
    public Task<PagedResult<BusinessNeedView>> SearchAsync(SearchBusinessNeedsQuery query, Guid callerCompanyId, CancellationToken ct)
    {
        var rows = Discoverable is { } view && CompanyActive && ScopesEligible &&
            view.AssociationScopeTenantIds.Contains(query.TenantId) &&
            (query.CompanyId is null || query.CompanyId == view.CompanyId)
            ? new List<BusinessNeedView> { view }
            : new List<BusinessNeedView>();
        return Task.FromResult(new PagedResult<BusinessNeedView>(rows, query.Page, query.PageSize, rows.Count));
    }
    public Task<BusinessNeedView?> GetDiscoverableAsync(Guid tenantId, Guid needId, Guid callerCompanyId, CancellationToken ct) =>
        Task.FromResult(Discoverable is { } view && view.BusinessNeedId == needId && CompanyActive && ScopesEligible &&
            view.AssociationScopeTenantIds.Contains(tenantId) ? view : null);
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

/// <summary>Membership benefit quota of the company's package; records consumption, registration and release requests.</summary>
public sealed class Benefits : IMemberBenefitBoundary, IMemberBenefitReleaseQueue
{
    public bool Allowed { get; set; } = true;
    public int Consumed { get; private set; }
    public readonly List<MemberBenefitRequest> ConsumeRequests = new();
    public readonly List<MemberBenefitRequest> Released = new();
    public readonly List<MemberBenefitRequest> Enqueued = new();
    public readonly List<(Guid Tenant, Guid Company, string Code, IReadOnlyList<string> References)> Registered = new();
    public MemberBenefitGate Gate => new(this, this);

    public Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct)
    {
        ConsumeRequests.Add(request);
        if (Allowed) Consumed++;
        return Task.FromResult(new MemberBenefitResult(Allowed, 10, Consumed, 10 - Consumed, null));
    }
    public Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct) { Released.Add(request); return Task.CompletedTask; }
    public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct)
    {
        Registered.Add((tenant, company, code, references));
        return Task.CompletedTask;
    }
    public Task EnqueueAsync(MemberBenefitRequest request, CancellationToken ct) { Enqueued.Add(request); return Task.CompletedTask; }
}

/// <summary>
/// In-memory conversations, messages and private attachments. It mirrors production scoping: a company only
/// sees its own conversations, clear history is per account and hides messages up to the stored sequence.
/// </summary>
public sealed class MessagingStore : IMessagingStore
{
    public readonly List<Conversation> Conversations = new();
    public readonly List<Guid> ClosedConnections = new();
    public readonly List<ConversationHistoryClear> Clears = new();
    public readonly List<Message> Messages = new();
    public readonly List<MessageReceipt> Receipts = new();
    public readonly List<MessageAttachment> Attachments = new();
    public ConnectionStatus ConnectionStatus { get; set; } = ConnectionStatus.CONNECTED;

    private bool OwnedBy(Conversation c, Guid company) => c.CompanyAId == company || c.CompanyBId == company;
    private long ClearedThrough(Guid conversation, Guid account) =>
        Clears.Where(c => c.ConversationId == conversation && c.AccountId == account).Select(c => c.ThroughSequence).DefaultIfEmpty(0).Max();
    private bool VisibleTo(Message m, Guid account) => m.Sequence > ClearedThrough(m.ConversationId, account);

    public Task<Conversation?> GetConversationAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Conversations.FirstOrDefault(c => c.ConversationId == id && OwnedBy(c, company)));
    public Task<ConversationRelationship?> GetRelationshipAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Conversations.Where(c => c.ConversationId == id && OwnedBy(c, company))
            .Select(c => new ConversationRelationship(c, c.CompanyAId, c.CompanyBId, ConnectionStatus)).FirstOrDefault());
    public Task<Conversation?> FindByConnectionAsync(Guid company, Guid connection, CancellationToken ct) =>
        Task.FromResult(Conversations.FirstOrDefault(c => c.ConnectionId == connection && OwnedBy(c, company)));
    public void Add(Conversation conversation) => Conversations.Add(conversation);
    public void Add(Message message)
    {
        if (message.Sequence == 0)
            message.Sequence = Messages.Where(m => m.ConversationId == message.ConversationId)
                .Select(m => m.Sequence).DefaultIfEmpty(0).Max() + 1;
        Messages.Add(message);
    }
    public void Add(MessageAttachment attachment) => Attachments.Add(attachment);
    public Task<Message?> GetMessageAsync(Guid conversation, Guid message, Guid account, CancellationToken ct) =>
        Task.FromResult(Messages.FirstOrDefault(m => m.ConversationId == conversation && m.MessageId == message && VisibleTo(m, account)));
    public Task<MessageReceipt?> GetReceiptAsync(Guid message, Guid account, CancellationToken ct) =>
        Task.FromResult(Receipts.FirstOrDefault(r => r.MessageId == message && r.RecipientAccountId == account));
    public void Add(MessageReceipt receipt) => Receipts.Add(receipt);
    public Task<PagedResult<MessageView>> ListAsync(Guid conversation, Guid account, int page, int size, CancellationToken ct)
    {
        var visible = Messages.Where(m => m.ConversationId == conversation && VisibleTo(m, account))
            .OrderByDescending(m => m.SentAt).ThenBy(m => m.MessageId).ToList();
        var rows = visible.Skip((page - 1) * size).Take(size).Select(m => MessageView.From(m,
            Attachments.Where(a => a.MessageId == m.MessageId).Select(AttachmentView.From).ToArray())).ToList();
        return Task.FromResult(new PagedResult<MessageView>(rows, page, size, visible.Count));
    }
    public Task<bool> IsAttachmentStoredAsync(string objectKey, CancellationToken ct) =>
        Task.FromResult(Attachments.Any(a => a.ObjectKey == objectKey));
    public Task<MessageAttachment?> GetAccessibleAttachmentAsync(Guid company, Guid account, Guid id, CancellationToken ct)
    {
        var attachment = Attachments.FirstOrDefault(a => a.MessageAttachmentId == id);
        if (attachment is null) return Task.FromResult<MessageAttachment?>(null);
        var message = Messages.FirstOrDefault(m => m.MessageId == attachment.MessageId);
        if (message is null || !VisibleTo(message, account)) return Task.FromResult<MessageAttachment?>(null);
        var owned = Conversations.Any(c => c.ConversationId == message.ConversationId && OwnedBy(c, company));
        return Task.FromResult<MessageAttachment?>(owned ? attachment : null);
    }
    public Task LockConversationAsync(Guid company, Guid conversation, CancellationToken ct)
    {
        if (!Conversations.Any(c => c.ConversationId == conversation && OwnedBy(c, company)))
            throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
        return Task.CompletedTask;
    }
    public Task<ConversationHistoryClear?> GetClearAsync(Guid request, CancellationToken ct) =>
        Task.FromResult(Clears.FirstOrDefault(c => c.RequestId == request));
    public Task<long> LatestSequenceAsync(Guid conversation, CancellationToken ct) =>
        Task.FromResult(Messages.Where(m => m.ConversationId == conversation).Select(m => (long?)m.Sequence).Max() ?? 0);
    public void Add(ConversationHistoryClear clear) => Clears.Add(clear);
    public Task CloseByConnectionAsync(Guid connection, CancellationToken ct)
    {
        ClosedConnections.Add(connection);
        var conversation = Conversations.FirstOrDefault(c => c.ConnectionId == connection);
        if (conversation is not null) conversation.Status = ConversationStatus.CLOSED;
        return Task.CompletedTask;
    }
}

/// <summary>
/// In-memory meetings, participants and connections. Get/Detail/History are scoped to companies on the
/// meeting's connection, matching the production store.
/// </summary>
public sealed class MeetingStore : IMeetingStore
{
    public readonly List<Connection> Connections = new();
    public readonly List<Meeting> Meetings = new();
    public readonly List<MeetingParticipant> Participants = new();
    public readonly List<MeetingHistory> History = new();
    public readonly List<Guid> Contexts = new();

    private bool OwnedBy(Guid company, Meeting meeting) =>
        Connections.Any(c => c.ConnectionId == meeting.ConnectionId && (c.CompanyAId == company || c.CompanyBId == company));

    public Task<IReadOnlyList<Guid>> TenantContextsAsync(Guid connection, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>(Contexts);
    public Task<Meeting?> ByRequestAsync(Guid account, Guid key, CancellationToken ct) =>
        Task.FromResult(Meetings.SingleOrDefault(m => m.CreatedByAccountId == account && m.ClientRequestId == key));
    public Task<List<Meeting>> UpcomingAsync(Guid connection, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(Meetings.Where(m => m.ConnectionId == connection && m.StartsAt > now &&
            (m.Status == MeetingStatus.PROPOSED || m.Status == MeetingStatus.CONFIRMED)).ToList());

    public Task<Connection?> ConnectionAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Connections.FirstOrDefault(c => c.ConnectionId == id && (c.CompanyAId == company || c.CompanyBId == company)));
    public Task<Meeting?> GetAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(Meetings.FirstOrDefault(m => m.MeetingId == id && OwnedBy(company, m)));
    public Task<List<MeetingParticipant>> ParticipantsAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Participants.Where(p => p.MeetingId == id).OrderBy(p => p.MeetingParticipantId).ToList());
    public void Add(Meeting meeting) => Meetings.Add(meeting);
    public void Add(MeetingParticipant participant) => Participants.Add(participant);
    public void Add(MeetingHistory history) => History.Add(history);
    public Task<MeetingDetailView?> DetailAsync(Guid company, Guid id, CancellationToken ct)
    {
        var meeting = Meetings.FirstOrDefault(m => m.MeetingId == id && OwnedBy(company, m));
        if (meeting is null) return Task.FromResult<MeetingDetailView?>(null);
        var participants = Participants.Where(p => p.MeetingId == id).OrderBy(p => p.MeetingParticipantId)
            .Select(p => new MeetingParticipantView(p.MeetingParticipantId, p.MeetingId, p.CompanyId, p.AccountId,
                p.ResponseStatus.ToString(), p.RespondedAt)).ToList();
        return Task.FromResult<MeetingDetailView?>(new MeetingDetailView(MeetingView.From(meeting), participants));
    }
    public Task<PagedResult<MeetingView>> ListAsync(Guid company, string? status, DateTimeOffset? from, DateTimeOffset? to, int page, int size, CancellationToken ct, string? view = null, Guid? account = null)
    {
        var rows = Meetings.Where(m => OwnedBy(company, m) && (status is null || m.Status.ToString() == status) &&
            (from is null || m.StartsAt >= from) && (to is null || m.StartsAt <= to)).Select(MeetingView.From).ToList();
        return Task.FromResult(new PagedResult<MeetingView>(rows, page, size, rows.Count));
    }
    public Task<PagedResult<MeetingHistoryView>?> HistoryAsync(Guid company, Guid id, int page, int size, CancellationToken ct)
    {
        if (!Meetings.Any(m => m.MeetingId == id && OwnedBy(company, m))) return Task.FromResult<PagedResult<MeetingHistoryView>?>(null);
        var rows = History.Where(h => h.MeetingId == id).OrderBy(h => h.OccurredAt).ThenBy(h => h.MeetingHistoryId)
            .Select(h => new MeetingHistoryView(h.MeetingHistoryId, h.MeetingId, h.EventType, h.Details, h.ChangedByAccountId, h.OccurredAt)).ToList();
        return Task.FromResult<PagedResult<MeetingHistoryView>?>(new PagedResult<MeetingHistoryView>(rows, page, size, rows.Count));
    }
}
