using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class MessagingStore(B2BNetworkingDbContext db, Application.Features.Meetings.ICompanyRepresentativeDirectory? representatives = null) : IMessagingStore
{
    private IQueryable<Conversation> Own(Guid company) => db.Conversations.Where(c => c.CompanyAId == company || c.CompanyBId == company);
    private IQueryable<Message> Visible(Guid account) => db.Messages.Where(m => !db.ConversationHistoryClears.Any(c =>
        c.AccountId == account && c.ConversationId == m.ConversationId && c.ThroughSequence >= m.Sequence));
    public async Task LockConversationAsync(Guid company, Guid conversation, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new RequestFailure(409, "MESSAGING_UNIT_OF_WORK_REQUIRED");
        // Every send and clear locks the same conversation before allocating/reading message order.
        // This prevents an in-flight older send from being hidden by a clear it did not precede.
        var found = db.Database.IsNpgsql()
            ? await db.Conversations.FromSqlInterpolated($"SELECT * FROM \"Conversation\" WHERE \"ConversationId\"={conversation} AND (\"CompanyAId\"={company} OR \"CompanyBId\"={company}) FOR UPDATE").ToListAsync(ct)
            : await Own(company).Where(c => c.ConversationId == conversation).ToListAsync(ct);
        if (found.Count == 0) throw new RequestFailure(404, "CONVERSATION_NOT_FOUND");
    }
    public Task<ConversationHistoryClear?> GetClearAsync(Guid request, CancellationToken ct) =>
        db.ConversationHistoryClears.AsNoTracking().SingleOrDefaultAsync(c => c.RequestId == request, ct);
    public async Task<long> LatestSequenceAsync(Guid conversation, CancellationToken ct) =>
        await db.Messages.Where(m => m.ConversationId == conversation).Select(m => (long?)m.Sequence).MaxAsync(ct) ?? 0;
    public void Add(ConversationHistoryClear clear) => db.ConversationHistoryClears.Add(clear);
    public Task<Conversation?> GetConversationAsync(Guid company, Guid id, CancellationToken ct) =>
        Own(company).SingleOrDefaultAsync(c => c.ConversationId == id, ct);
    public Task<ConversationRelationship?> GetRelationshipAsync(Guid company, Guid id, CancellationToken ct) =>
        (from conversation in Own(company).AsNoTracking()
         join connection in db.Connections.AsNoTracking() on conversation.ConnectionId equals connection.ConnectionId
         where conversation.ConversationId == id
         select new ConversationRelationship(conversation, connection.CompanyAId, connection.CompanyBId, connection.Status))
        .SingleOrDefaultAsync(ct);
    public Task<Conversation?> FindByConnectionAsync(Guid company, Guid connection, CancellationToken ct) =>
        Own(company).SingleOrDefaultAsync(c => c.ConnectionId == connection, ct);
    public void Add(Conversation conversation) => db.Conversations.Add(conversation);
    public void Add(Message message) => db.Messages.Add(message);
    public void Add(MessageAttachment attachment) => db.MessageAttachments.Add(attachment);
    public Task<Message?> GetMessageAsync(Guid conversation, Guid message, Guid account, CancellationToken ct) =>
        Visible(account).SingleOrDefaultAsync(m => m.MessageId == message && m.ConversationId == conversation, ct);
    public Task<MessageReceipt?> GetReceiptAsync(Guid message, Guid account, CancellationToken ct) =>
        db.MessageReceipts.SingleOrDefaultAsync(r => r.MessageId == message && r.RecipientAccountId == account, ct);
    public void Add(MessageReceipt receipt) => db.MessageReceipts.Add(receipt);
    public async Task<PagedResult<MessageView>> ListAsync(Guid conversation, Guid account, int page, int size, CancellationToken ct)
    {
        var query = Visible(account).AsNoTracking().Where(x => x.ConversationId == conversation);
        var count = await query.CountAsync(ct);
        var messages = await query.OrderByDescending(x => x.SentAt).ThenBy(x => x.MessageId)
            .Skip(new Pagination(page, size).Offset).Take(size).ToListAsync(ct);
        var ids = messages.Select(x => x.MessageId).ToArray();
        var visibleIds = ids;
        var files = await db.MessageAttachments.AsNoTracking().Where(x => visibleIds.Contains(x.MessageId))
            .OrderBy(x => x.MessageAttachmentId).ToListAsync(ct);
        var receipts = await db.MessageReceipts.AsNoTracking().Where(x => ids.Contains(x.MessageId) && x.RecipientAccountId == account).ToListAsync(ct);
        // Only the actual sender gets an aggregate. Acknowledge rejects the sender company,
        // so persisted receipts belong to the partner; no recipient identity is returned.
        var sentIds = messages.Where(x => x.SenderAccountId == account).Select(x => x.MessageId).ToArray();
        var partner = await db.MessageReceipts.AsNoTracking().Where(x => sentIds.Contains(x.MessageId))
            .GroupBy(x => x.MessageId).Select(g => new { MessageId = g.Key,
                DeliveredAt = g.Min(x => x.DeliveredAt), ReadAt = g.Min(x => x.ReadAt) }).ToDictionaryAsync(x => x.MessageId, ct);
        var senderIds = messages.Select(x => x.SenderAccountId).Distinct().ToArray();
        var senderCompanies = messages.Select(x => x.SenderCompanyId).Distinct().ToArray();
        var names = new Dictionary<(Guid, Guid), string>();
        if (representatives is not null)
            foreach (var company in senderCompanies)
            {
                try
                {
                    foreach (var person in await representatives.GetAsync(company, ct))
                        if (senderIds.Contains(person.AccountId)) names[(person.AccountId, company)] = person.DisplayName;
                }
                catch (RequestFailure e) when (e.Status == 503) { /* A name lookup must not make persisted chat unreadable. */ }
            }
        var fileLookup = files.ToLookup(x => x.MessageId); var receiptLookup = receipts.ToDictionary(x => x.MessageId);
        return new(messages.Select(x => MessageView.From(x, fileLookup[x.MessageId].Select(AttachmentView.From).ToArray(),
            receiptLookup.TryGetValue(x.MessageId, out var receipt) ? new(receipt.DeliveredAt, receipt.ReadAt) : null,
            partner.TryGetValue(x.MessageId, out var status) ? new(status.DeliveredAt, status.ReadAt) : null) with { SenderName = names.GetValueOrDefault((x.SenderAccountId, x.SenderCompanyId)) }).ToArray(), page, size, count);
    }
    public Task<int> UnreadAsync(Guid company, Guid account, CancellationToken ct) =>
        Visible(account).AsNoTracking().Where(m => m.SenderCompanyId != company &&
            Own(company).Any(c => c.ConversationId == m.ConversationId) &&
            !db.MessageReceipts.Any(r => r.MessageId == m.MessageId && r.RecipientAccountId == account && r.ReadAt != null)).CountAsync(ct);
    public Task<bool> IsAttachmentStoredAsync(string objectKey, CancellationToken ct) =>
        db.MessageAttachments.AsNoTracking().AnyAsync(x => x.ObjectKey == objectKey, ct);
    public Task<MessageAttachment?> GetAccessibleAttachmentAsync(Guid company, Guid account, Guid id, CancellationToken ct) =>
        db.MessageAttachments.AsNoTracking().SingleOrDefaultAsync(a => a.MessageAttachmentId == id &&
            Visible(account).Any(m => m.MessageId == a.MessageId &&
                Own(company).Any(c => c.ConversationId == m.ConversationId)), ct);
    public async Task CloseByConnectionAsync(Guid connection, CancellationToken ct)
    {
        var conversation = await db.Conversations.SingleOrDefaultAsync(c => c.ConnectionId == connection, ct);
        conversation?.Close(); // Tracked entity committed by the existing Connection unit of work.
    }
}
