using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeSupportStore : ISupportRequestStore, ISupportWriteStore, ISupportMessageStore, ISupportAttachmentStore, IAssociationSupportInbox, ICompanySupportRelations
{
    public FakePlatformLists Lists { get; } = new();
    public List<SupportRequest> Requests => Lists.Support;
    public List<SupportMessage> Messages { get; } = [];
    public List<SupportAttachment> Attachments { get; } = [];
    public List<OutboxMessage> Notices { get; } = [];
    public List<SupportAttachment> Removed { get; } = [];
    public HashSet<Guid> RelatedTenants { get; } = [TestData.TenantId];
    public Tenant Tenant { get; set; } = TestData.Tenant();
    public int Saves { get; private set; }
    public int Reads { get; private set; }
    public Exception? Failure { get; set; }
    public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct) => work();
    public Task<SupportRequest?> LockAsync(Guid? tenant, Guid id, CancellationToken ct) => Task.FromResult(Requests.SingleOrDefault(r => r.SupportRequestId == id && (tenant is null || r.TenantId == tenant)));
    public void Add(object entity)
    {
        switch (entity)
        {
            case SupportRequest row: Requests.Add(row); break;
            case SupportMessage row: Messages.Add(row); break;
            case SupportAttachment row: Attachments.Add(row); break;
            case OutboxMessage row: Notices.Add(row); break;
            default: throw new NotSupportedException(entity.GetType().Name);
        }
    }
    public void Remove(SupportAttachment[] rows) { foreach (var row in rows) { Attachments.Remove(row); Removed.Add(row); } }
    public Task SaveAsync(CancellationToken ct) { if (Failure is not null) throw Failure; Saves++; return Task.CompletedTask; }
    public Task<SupportRequestData?> GetTenantRequestAsync(Guid tenant, Guid id, CancellationToken ct) { Reads++; return Task.FromResult(Data(Requests.SingleOrDefault(r => r.SupportRequestId == id && r.TenantId == tenant))); }
    public Task<SupportRequestData?> GetCompanyRequestAsync(Guid company, Guid id, CancellationToken ct) { Reads++; return Task.FromResult(Data(Requests.SingleOrDefault(r => r.SupportRequestId == id && r.RequesterCompanyId == company))); }
    public Task<SupportRequestData?> GetByIdAsync(Guid id, CancellationToken ct) { Reads++; return Task.FromResult(Data(Requests.SingleOrDefault(r => r.SupportRequestId == id && r.RecipientTenantId is null))); }
    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct) => Task.FromResult(Tenant.TenantId == id ? Tenant : null);
    public Task<string?> RecipientNameAsync(Guid tenant, CancellationToken ct) => Task.FromResult(tenant == Tenant.TenantId ? Tenant.LegalName : null);
    private SupportRequestData? Data(SupportRequest? row) => row is null ? null : new(row, row.RecipientTenantId == Tenant.TenantId ? Tenant.LegalName : null);
    public Task<SupportMessage?> ExistingAsync(Guid id, Guid actor, Guid client, CancellationToken ct) => Task.FromResult(Messages.SingleOrDefault(m => m.SupportRequestId == id && m.AuthorAccountId == actor && m.ClientRequestId == client));
    public Task<SupportAuthorRole?> LastAuthorAsync(Guid id, CancellationToken ct) => Task.FromResult(Messages.Where(m => m.SupportRequestId == id && m.AuthorRole != SupportAuthorRole.SYSTEM).OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.MessageId).Select(m => (SupportAuthorRole?)m.AuthorRole).FirstOrDefault());
    public Task<SupportAttachment[]> PendingAsync(Guid id, Guid actor, Guid[] ids, CancellationToken ct) => Task.FromResult(Attachments.Where(a => a.SupportRequestId == id && a.UploadedByAccountId == actor && a.MessageId is null && ids.Contains(a.AttachmentId)).ToArray());
    public Task<int> PendingCountAsync(Guid id, Guid actor, CancellationToken ct) => Task.FromResult(Attachments.Count(a => a.SupportRequestId == id && a.UploadedByAccountId == actor && a.MessageId is null));
    public Task<SupportAttachment?> FindAsync(Guid id, Guid attachment, Guid actor, CancellationToken ct) => Task.FromResult(Attachments.SingleOrDefault(a => a.SupportRequestId == id && a.AttachmentId == attachment && (a.MessageId is not null || a.UploadedByAccountId == actor)));
    public Task<SupportAttachment[]> LockExpiredAsync(DateTimeOffset cutoff, CancellationToken ct) => Task.FromResult(Attachments.Where(a => a.MessageId is null && a.CreatedAt < cutoff).OrderBy(a => a.CreatedAt).Take(500).ToArray());
    public Task<SupportMessagePage> MessagesAsync(Guid id, int page, int size, CancellationToken ct)
    {
        Reads++;
        var rows = Messages.Where(m => m.SupportRequestId == id).OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.MessageId).ToArray();
        return Task.FromResult(new SupportMessagePage(rows.Skip((page - 1) * size).Take(size).Select(m => new SupportMessageView(m.MessageId, m.AuthorAccountId, m.AuthorRole.ToString(), m.Kind.ToString(), m.Body, m.CreatedAt, Attachments.Where(a => a.MessageId == m.MessageId).Select(a => new SupportAttachmentView(a.AttachmentId, a.FileName, a.ContentType)).ToArray())).ToArray(), page, size, rows.Length));
    }
    public Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid company, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(RelatedTenants);
    public Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(IReadOnlySet<Guid> ids, CancellationToken ct) => Task.FromResult<IReadOnlyList<SupportRecipient>>((ids.Contains(Tenant.TenantId) && Tenant.Status is TenantStatus.ACTIVE or TenantStatus.SUSPENDED) ? [new(Tenant.TenantId, Tenant.LegalName)] : []);
    public Task<SupportRequestData?> GetAsync(Guid tenant, Guid id, CancellationToken ct) { Reads++; return Task.FromResult(Data(Requests.SingleOrDefault(r => r.SupportRequestId == id && r.RecipientTenantId == tenant))); }
    public Task<SupportRequestPage> ListAsync(Guid tenant, int page, int size, CancellationToken ct)
    {
        Reads++;
        var rows = Requests.Where(r => r.RecipientTenantId == tenant).OrderByDescending(r => r.CreatedAt).ThenBy(r => r.SupportRequestId).ToArray();
        return Task.FromResult(new SupportRequestPage(rows.Skip((page - 1) * size).Take(size).ToArray(), rows.Length));
    }
    public async Task<SupportAttachment> SeedFile(FakePrivateFiles files, Guid request, Guid actor, bool attached = true, DateTimeOffset? created = null)
    {
        var id = Guid.NewGuid();
        var stored = await files.PutAsync("support", request, id, TestData.SupportImage, default);
        Guid? messageId = null;
        if (attached)
        {
            var message = SupportRules.Activity(Requests.Single(r => r.SupportRequestId == request), actor, "AA", "REPLY", "Evidence", created ?? TestData.Now).Message;
            Messages.Add(message);
            messageId = message.MessageId;
        }
        var row = new SupportAttachment { AttachmentId = id, SupportRequestId = request, UploadedByAccountId = actor, MessageId = messageId, FileName = "proof.jpg", ContentType = "image/jpeg", ObjectKey = stored.ObjectKey, ChecksumSha256 = stored.ChecksumSha256, Size = stored.Size, CreatedAt = created ?? TestData.Now };
        Attachments.Add(row);
        return row;
    }
}
