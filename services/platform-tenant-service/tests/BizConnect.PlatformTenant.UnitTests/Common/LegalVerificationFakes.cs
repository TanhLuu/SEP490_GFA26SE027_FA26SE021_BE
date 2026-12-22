using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using LegalCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeLegalStore : IAssociationVerificationReader, IAssociationVerificationFiles, IAssociationVerificationWriter
{
    public Tenant Tenant { get; private set; } = TestData.Tenant();
    public AssociationRegistration Registration { get; set; }
    public List<LegalCase> Cases { get; private set; } = [];
    public List<AssociationVerificationDocument> Documents { get; private set; } = [];
    public List<AssociationVerificationHistory> History { get; private set; } = [];
    public List<OutboxMessage> Outbox { get; private set; } = [];
    public List<AssociationChangeFile> ChangeFiles { get; } = [];
    public Exception? CommitFailure { get; set; }
    public int Saves { get; private set; }
    public FakeLegalStore() => Registration = TestData.Registration(Tenant);
    public LegalCase Seed(AssociationVerificationStatus status = AssociationVerificationStatus.DRAFT, AssociationVerificationKind kind = AssociationVerificationKind.INITIAL)
    {
        var row = new LegalCase { VerificationId=Guid.NewGuid(),TenantId=Tenant.TenantId,Kind=kind,Status=status,CreatedAt=TestData.Now.AddDays(-2),UpdatedAt=TestData.Now.AddDays(-2),Version=1,RequestedDocumentTypes=kind == AssociationVerificationKind.REVERIFICATION ? ["ESTABLISHMENT"] : [],SubmittedAt=status == AssociationVerificationStatus.SUBMITTED ? TestData.Now.AddDays(-1) : null,DecidedAt=status == AssociationVerificationStatus.APPROVED ? TestData.Now.AddDays(-1) : null };
        Cases.Add(row); return row;
    }
    public async Task<AssociationVerificationDocument> SeedDocument(LegalCase row, FakePrivateFiles storage, DateTimeOffset? at = null)
    {
        var id = Guid.NewGuid(); var stored = await storage.PutAsync("tenant-legal",row.VerificationId,id,TestData.SupportImage,default);
        var document = new AssociationVerificationDocument { DocumentId=id,VerificationId=row.VerificationId,DocumentTypeCode="ESTABLISHMENT",DocumentTypeName="Establishment decision",Required=true,FileName="decision.jpg",ContentType="image/jpeg",Size=stored.Size,ObjectKey=stored.ObjectKey,ChecksumSha256=stored.ChecksumSha256,UploadedAt=at ?? TestData.Now,UploadedByAccountId=TestData.AccountId };
        Documents.Add(document); return document;
    }
    public Task<AssociationRegistration?> RegistrationAsync(Guid id,CancellationToken ct) => Task.FromResult<AssociationRegistration?>(Registration.AssociationRegistrationId == id ? Registration : null);
    public Task<Tenant?> TenantAsync(Guid id,CancellationToken ct) => Task.FromResult<Tenant?>(Tenant.TenantId == id ? Tenant : null);
    public Task<LegalCase?> CaseAsync(Guid id,bool tracking,CancellationToken ct) => Task.FromResult(Cases.SingleOrDefault(c => c.VerificationId == id));
    public Task<LegalCase?> OpenAsync(Guid tenant,bool tracking,CancellationToken ct) => Task.FromResult(Cases.SingleOrDefault(c => c.TenantId == tenant && c.IsOpen()));
    public Task<LegalCase[]> CasesAsync(Guid tenant,CancellationToken ct) => Task.FromResult(Cases.Where(c => c.TenantId == tenant).OrderByDescending(c => c.CreatedAt).Take(20).ToArray());
    public Task<(AssociationVerificationQueueRow[] Items, int Total)> QueueAsync(AssociationVerificationStatus[]? statuses, DateTimeOffset? dueBy, int page, int pageSize, CancellationToken ct, DateTimeOffset? submittedBefore = null)
    {
        var matches = Cases.Where(c => c.TenantId == Tenant.TenantId && (statuses == null || statuses.Contains(c.Status))
            && (dueBy == null || c.DueAt <= dueBy)
            && (submittedBefore == null || c.Status == AssociationVerificationStatus.SUBMITTED && c.SubmittedAt < submittedBefore)).ToArray();
        var ordered = matches.OrderBy(c => c.Status == AssociationVerificationStatus.SUBMITTED ? 0 : 1).ThenBy(c => c.Status == AssociationVerificationStatus.SUBMITTED ? c.SubmittedAt : null).ThenByDescending(c => c.UpdatedAt);
        var items = ordered.ThenBy(c => c.VerificationId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new AssociationVerificationQueueRow(c, Tenant.LegalName, Tenant.Status,
                Documents.Count(d => d.VerificationId == c.VerificationId && d.RemovedAt == null), Self(c))).ToArray();
        return Task.FromResult((items, matches.Length));
    }
    public Task<DateTimeOffset?> VerifiedAtAsync(Guid tenant,CancellationToken ct) => Task.FromResult(Cases.Where(c => c.TenantId == tenant && c.Status == AssociationVerificationStatus.APPROVED && !Self(c)).Max(c => c.DecidedAt));
    /// <summary>Tax IDs held by other associations.</summary>
    public HashSet<string> TakenTaxIds { get; } = [];
    public Task<bool> TaxIdTakenAsync(string taxId,Guid except,CancellationToken ct) => Task.FromResult(TakenTaxIds.Contains(taxId));
    public Task<bool> ApprovedAsync(Guid tenant,CancellationToken ct) => Task.FromResult(Cases.Any(c => c.TenantId == tenant && c.Status == AssociationVerificationStatus.APPROVED));
    public Task<LegalCase[]> ApprovedCasesAsync(Guid tenant,CancellationToken ct) => Task.FromResult(Cases.Where(c => c.TenantId == tenant && c.Status == AssociationVerificationStatus.APPROVED).ToArray());
    private bool Self(LegalCase c) => c.Kind == AssociationVerificationKind.REVERIFICATION && c.Severity == AssociationVerificationSeverity.NOTICE && Registration.ApprovedTenantId == c.TenantId
        && History.Any(h => h.VerificationId == c.VerificationId && h.FromStatus == null && h.ChangedByAccountId == Registration.SubmittedByAccountId);
    public Task<Guid[]> SelfSubmittedAsync(Guid[] ids,CancellationToken ct) => Task.FromResult(Cases.Where(c => ids.Contains(c.VerificationId) && Self(c)).Select(c => c.VerificationId).ToArray());
    public Task<bool> AdministeredByAsync(Guid tenant,Guid account,CancellationToken ct) => Task.FromResult(Registration.ApprovedTenantId == tenant && Registration.SubmittedByAccountId == account);
    public Task FlushAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<int> CountCurrentAsync(Guid id,CancellationToken ct,string? type = null) =>
        Task.FromResult(Documents.Count(d => d.VerificationId == id && d.RemovedAt == null && (type == null || d.DocumentTypeCode == type)));
    public Task<AssociationVerificationDocument?> FindAsync(Guid id,Guid? verification,Guid? tenant,bool tracking,CancellationToken ct) => Task.FromResult(Documents.SingleOrDefault(d => d.DocumentId == id && (verification == null || d.VerificationId == verification) && (tenant == null || Cases.Any(c => c.VerificationId == d.VerificationId && c.TenantId == tenant))));
    public Task<AssociationVerificationDocument[]> DocumentsAsync(Guid[] ids,CancellationToken ct,bool includeRemoved = false) => Task.FromResult(Documents.Where(d => ids.Contains(d.VerificationId) && (includeRemoved || d.RemovedAt == null)).OrderBy(d => d.UploadedAt).ToArray());
    public Task<AssociationVerificationHistory[]> HistoryAsync(Guid[] ids,CancellationToken ct) => Task.FromResult(History.Where(h => ids.Contains(h.VerificationId)).OrderBy(h => h.ChangedAt).ToArray());
    public Task<AssociationChangeFile[]> SubmittedChangesAsync(Guid tenant,CancellationToken ct) => Task.FromResult(tenant == Tenant.TenantId ? ChangeFiles.Take(100).ToArray() : []);
    public async Task InLockAsync(Guid tenant,Func<Tenant?,Task> work,CancellationToken ct)
    {
        var options = new JsonSerializerOptions { ReferenceHandler=ReferenceHandler.Preserve };
        string Save<T>(T value) => JsonSerializer.Serialize(value,options);
        T Load<T>(string value) => JsonSerializer.Deserialize<T>(value,options)!;
        var beforeTenant=Save(Tenant); var beforeCases=Save(Cases); var beforeDocuments=Save(Documents); var beforeHistory=History.ToArray(); var beforeOutbox=Save(Outbox);
        try { await work(tenant == Tenant.TenantId ? Tenant : null); if (CommitFailure is not null) throw CommitFailure; Saves++; }
        catch { Tenant=Load<Tenant>(beforeTenant); Cases=Load<List<LegalCase>>(beforeCases); Documents=Load<List<AssociationVerificationDocument>>(beforeDocuments); History=[.. beforeHistory]; Outbox=Load<List<OutboxMessage>>(beforeOutbox); throw; }
    }
    public void AddCase(LegalCase row) => Cases.Add(row);
    public void AddDocument(AssociationVerificationDocument row) => Documents.Add(row);
    public void RemoveDocument(AssociationVerificationDocument row) => Documents.Remove(row);
    public void AddHistory(AssociationVerificationHistory row) => History.Add(row);
    public void AddOutbox(OutboxMessage row) => Outbox.Add(row);
}
