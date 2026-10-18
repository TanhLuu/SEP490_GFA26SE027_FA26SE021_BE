using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Messaging;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class MessagingRepository(B2BNetworkingDbContext db) : IMessagingRepository
{
    private IQueryable<Conversation> Own(Guid company) => db.Conversations.Where(c => c.CompanyAId == company || c.CompanyBId == company);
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
    public Task<Message?> GetMessageAsync(Guid conversation, Guid message, CancellationToken ct) =>
        db.Messages.SingleOrDefaultAsync(m => m.MessageId == message && m.ConversationId == conversation, ct);
    public Task<MessageReceipt?> GetReceiptAsync(Guid message, Guid account, CancellationToken ct) =>
        db.MessageReceipts.SingleOrDefaultAsync(r => r.MessageId == message && r.RecipientAccountId == account, ct);
    public void Add(MessageReceipt receipt) => db.MessageReceipts.Add(receipt);
    public async Task<PagedResult<MessageView>> ListAsync(Guid conversation, Guid account, int page, int size, CancellationToken ct)
    {
        var query = db.Messages.AsNoTracking().Where(x => x.ConversationId == conversation);
        var count = await query.CountAsync(ct);
        var messages = await query.OrderByDescending(x => x.SentAt).ThenBy(x => x.MessageId)
            .Skip(new Pagination(page, size).Offset).Take(size).ToListAsync(ct);
        var ids = messages.Select(x => x.MessageId).ToArray();
        var visibleIds = messages.Where(x => x.DeletedAt is null).Select(x => x.MessageId).ToArray();
        var files = await db.MessageAttachments.AsNoTracking().Where(x => visibleIds.Contains(x.MessageId))
            .OrderBy(x => x.MessageAttachmentId).ToListAsync(ct);
        var receipts = await db.MessageReceipts.AsNoTracking().Where(x => ids.Contains(x.MessageId) && x.RecipientAccountId == account).ToListAsync(ct);
        // Only the actual sender gets an aggregate. Acknowledge rejects the sender company,
        // so persisted receipts belong to the partner; no recipient identity is returned.
        var sentIds = messages.Where(x => x.SenderAccountId == account && x.DeletedAt is null).Select(x => x.MessageId).ToArray();
        var partner = await db.MessageReceipts.AsNoTracking().Where(x => sentIds.Contains(x.MessageId))
            .GroupBy(x => x.MessageId).Select(g => new { MessageId = g.Key,
                DeliveredAt = g.Min(x => x.DeliveredAt), ReadAt = g.Min(x => x.ReadAt) }).ToDictionaryAsync(x => x.MessageId, ct);
        var senderIds = messages.Select(x => x.SenderAccountId).Distinct().ToArray();
        var senderCompanies = messages.Select(x => x.SenderCompanyId).Distinct().ToArray();
        var cards = await db.BusinessCards.AsNoTracking().Where(c => senderIds.Contains(c.OwnerAccountId) && senderCompanies.Contains(c.CompanyId) && c.Status == "ACTIVE")
            .OrderByDescending(c => c.IssuedAt).ToListAsync(ct);
        var names = cards.GroupBy(c => (c.OwnerAccountId, c.CompanyId)).ToDictionary(g => g.Key, g => g.First().DisplayName);
        var fileLookup = files.ToLookup(x => x.MessageId); var receiptLookup = receipts.ToDictionary(x => x.MessageId);
        return new(messages.Select(x => MessageView.From(x, fileLookup[x.MessageId].Select(AttachmentView.From).ToArray(),
            receiptLookup.TryGetValue(x.MessageId, out var receipt) ? new(receipt.DeliveredAt, receipt.ReadAt) : null,
            partner.TryGetValue(x.MessageId, out var status) ? new(status.DeliveredAt, status.ReadAt) : null) with { SenderName = names.GetValueOrDefault((x.SenderAccountId, x.SenderCompanyId)) }).ToArray(), page, size, count);
    }
    public Task<int> UnreadAsync(Guid company, Guid account, CancellationToken ct) =>
        db.Messages.AsNoTracking().Where(m => m.SenderCompanyId != company && m.DeletedAt == null &&
            Own(company).Any(c => c.ConversationId == m.ConversationId) &&
            !db.MessageReceipts.Any(r => r.MessageId == m.MessageId && r.RecipientAccountId == account && r.ReadAt != null)).CountAsync(ct);
    public Task<bool> IsAttachmentStoredAsync(string objectKey, CancellationToken ct) =>
        db.MessageAttachments.AsNoTracking().AnyAsync(x => x.ObjectKey == objectKey, ct);
    public Task<MessageAttachment?> GetAccessibleAttachmentAsync(Guid company, Guid id, CancellationToken ct) =>
        db.MessageAttachments.AsNoTracking().SingleOrDefaultAsync(a => a.MessageAttachmentId == id &&
            db.Messages.Any(m => m.MessageId == a.MessageId && m.DeletedAt == null &&
                Own(company).Any(c => c.ConversationId == m.ConversationId)), ct);
    public async Task CloseByConnectionAsync(Guid connection, CancellationToken ct)
    {
        var conversation = await db.Conversations.SingleOrDefaultAsync(c => c.ConnectionId == connection, ct);
        conversation?.Close(); // Tracked entity committed by the existing Connection unit of work.
    }
}
