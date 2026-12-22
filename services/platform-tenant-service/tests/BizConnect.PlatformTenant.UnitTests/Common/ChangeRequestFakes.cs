using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeChangeRequests : ITenantChangeRequestStore, ITenantChangeUnit
{
    public Tenant Tenant { get; private set; } = TestData.Tenant();
    public TenantProfile Profile => Tenant.Profile!;
    public List<TenantChangeRequest> Requests { get; private set; } = [];
    public List<TenantChangeAttachment> Files { get; private set; } = [];
    public List<TenantProfileChange> Changes { get; private set; } = [];
    /// <summary>Notices written in the same write; dropped when the write fails.</summary>
    public List<OutboxMessage> Outbox { get; } = [];
    public int Saves { get; private set; }
    public Exception? Failure { get; set; }
    public TenantChangeRequest Seed(TenantChangeRequestStatus status = TenantChangeRequestStatus.AWAITING_TENANT)
    {
        var row = new TenantChangeRequest { RequestId = Guid.NewGuid(), TenantId = Tenant.TenantId, Status = status, Reason = "Update business identity", ProposedDisplayName = "New association", RequestedByAccountId = TestData.AccountId, CreatedAt = TestData.Now, UpdatedAt = TestData.Now, Version = 1, SubmittedAt = status == TenantChangeRequestStatus.SUBMITTED ? TestData.Now : null };
        Requests.Add(row); return row;
    }
    public Task<IReadOnlyList<TenantChangeRequest>> ListAsync(Guid? tenant, TenantChangeRequestStatus? status, CancellationToken ct, DateTimeOffset? submittedBefore = null) => Task.FromResult<IReadOnlyList<TenantChangeRequest>>(Requests.Where(r => (tenant == null || r.TenantId == tenant) && (status == null || r.Status == status) && (submittedBefore == null || r.Status == TenantChangeRequestStatus.SUBMITTED && r.SubmittedAt < submittedBefore)).OrderBy(r => tenant == null && r.Status == TenantChangeRequestStatus.SUBMITTED ? 0 : 1).ThenBy(r => tenant == null && r.Status == TenantChangeRequestStatus.SUBMITTED ? r.SubmittedAt : null).ThenByDescending(r => r.UpdatedAt).ThenBy(r => r.RequestId).Take(100).ToArray());
    public Task<TenantChangeRequest?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Requests.SingleOrDefault(r => r.RequestId == id));
    public Task<IReadOnlyList<TenantChangeAttachmentInfo>> AttachmentsAsync(TenantChangeRequest request, CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantChangeAttachmentInfo>>(Files.Where(f => f.RequestId == request.RequestId).OrderBy(f => f.CreatedAt).Select(f => new TenantChangeAttachmentInfo(f.AttachmentId, f.FileName, f.ContentType, f.Size, f.CreatedAt, request.SubmittedAt is { } at && f.CreatedAt <= at, f.DocumentTypeCode, f.DocumentTypeName, f.RemovedAt)).ToArray());
    public Task<TenantChangeAttachment?> AttachmentAsync(Guid request, Guid file, CancellationToken ct) => Task.FromResult(Files.SingleOrDefault(f => f.RequestId == request && f.AttachmentId == file));
    public Task<IReadOnlyList<TenantProfileChange>> ProfileChangesAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantProfileChange>>(Changes.Where(c => c.TenantId == tenant).OrderByDescending(c => c.ChangedAt).ThenBy(c => c.ChangeId).Take(200).ToArray());
    public Task<IReadOnlyDictionary<Guid,string>> TenantNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid,string>>(ids.Contains(Tenant.TenantId) ? new Dictionary<Guid,string> { [Tenant.TenantId] = Profile.DisplayName } : new());
    public Task<T> CurrentAsync<T>(Guid tenant, Func<Tenant?,T> project, CancellationToken ct) => Task.FromResult(project(tenant == Tenant.TenantId ? Tenant : null));
    public async Task<T> WriteAsync<T>(Guid tenant, Func<Task> guard, Func<ITenantChangeUnit?,Task<T>> work, CancellationToken ct)
    {
        var options = new JsonSerializerOptions { ReferenceHandler = ReferenceHandler.Preserve };
        string Save<TValue>(TValue value) => JsonSerializer.Serialize(value, options);
        TValue Load<TValue>(string value) => JsonSerializer.Deserialize<TValue>(value, options)!;
        var beforeTenant = Save(Tenant); var beforeRequests = Save(Requests); var beforeFiles = Save(Files); var beforeChanges = Save(Changes); var beforeOutbox = Outbox.Count;
        try
        {
            await guard(); if (Failure is not null) throw Failure;
            var result = await work(tenant == Tenant.TenantId ? this : null); Saves++; return result;
        }
        catch
        {
            Tenant = Load<Tenant>(beforeTenant); Requests = Load<List<TenantChangeRequest>>(beforeRequests);
            Files = Load<List<TenantChangeAttachment>>(beforeFiles); Changes = Load<List<TenantProfileChange>>(beforeChanges); Outbox.RemoveRange(beforeOutbox, Outbox.Count - beforeOutbox); throw;
        }
    }
    public Task<TenantChangeRequest?> RequestAsync(Guid id) => FindAsync(id, default);
    public Task<bool> HasOpenRequestAsync() => Task.FromResult(Requests.Any(r => r.TenantId == Tenant.TenantId && r.Status is TenantChangeRequestStatus.AWAITING_TENANT or TenantChangeRequestStatus.SUBMITTED));
    public Task<int> AttachmentCountAsync(Guid request) => Task.FromResult(Files.Count(f => f.RequestId == request && f.RemovedAt == null));
    /// <summary>Tax IDs held by other associations.</summary>
    public HashSet<string> TakenTaxIds { get; } = [];
    public Task<bool> TaxIdTakenAsync(string taxId) => Task.FromResult(TakenTaxIds.Contains(taxId));
    public Task<TenantChangeAttachment?> AttachmentAsync(Guid request, Guid file) => AttachmentAsync(request, file, default);
    public void Add(object row) { switch (row) { case TenantChangeRequest r: Requests.Add(r); break; case TenantChangeAttachment f: Files.Add(f); break; case TenantProfileChange c: Changes.Add(c); break; case OutboxMessage m: Outbox.Add(m); break; default: throw new ArgumentException("Unexpected entity"); } }
    public void Remove(object row) { if (row is TenantChangeAttachment file) Files.Remove(file); else throw new ArgumentException("Unexpected entity"); }
}

public sealed class FakeDocumentCatalog : IAssociationDocumentCatalog
{
    public IReadOnlyList<AssociationDocumentType> Types { get; set; } = [new("ESTABLISHMENT", "Establishment decision", null, true)];
    public Exception? Failure { get; set; }
    public int Reads { get; private set; }
    public Task<IReadOnlyList<AssociationDocumentType>> ListAsync(CancellationToken ct) { Reads++; if (Failure is not null) throw Failure; return Task.FromResult(Types); }
}
