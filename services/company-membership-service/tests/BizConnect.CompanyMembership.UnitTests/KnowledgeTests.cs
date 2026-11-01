using System.Text;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

/// <summary>FN-032 association knowledge documents and assistant messages. AI ingestion is a fake client.</summary>
public sealed partial class KnowledgeTests
{
    private sealed class FakeKnowledgeAi : IAiKnowledgeClient
    {
        public bool FailPurge { get; set; }
        public readonly List<(Guid Document, bool Active)> Activations = new();
        public readonly List<Guid> Purged = new();
        public Task<KnowledgeIngestResult> UploadAsync(Guid tenant, Guid document, int version, string title, string filename, string contentType, Stream stream, CancellationToken ct)
            => Task.FromResult(new KnowledgeIngestResult(1200, 1, Path.GetExtension(filename).TrimStart('.')));
        public Task SetActiveAsync(Guid tenant, Guid document, int sourceVersion, bool active, CancellationToken ct) { Activations.Add((document, active)); return Task.CompletedTask; }
        public Task PurgeAsync(Guid tenant, Guid document, CancellationToken ct)
        {
            if (FailPurge) throw new HttpRequestException("ai down");
            Purged.Add(document);
            return Task.CompletedTask;
        }
    }

    private readonly CmHarness _h = new();
    private readonly FakeKnowledgeAi _ai = new();
    private readonly AssociationKnowledgeOptions _options = new(1024 * 1024, 2, [".txt", ".docx"], 4096, TimeSpan.FromMinutes(10), 50);
    private static async Task<BusinessException> Fails(Func<Task> action) => await Assert.ThrowsAsync<BusinessException>(action);

    public KnowledgeTests()
    {
        _h.Actor.Tenant = _h.TenantId;
        _h.Store.Add(new AssociationAiPolicy { ScopeKey = "PLATFORM", Disclaimer = "Thong tin chi mang tinh tham khao.",
            NoEvidenceMessage = "Chua co du lieu de tra loi.", Version = 1 });
    }

    private AssociationKnowledgeService Service() => new(_h.Store, _h.Actor, _ai, _options, _h.Clock);
    private Task<AssociationKnowledgeDocument> Upload(string file = "dieu-le.txt", string text = "Dieu le hiep hoi doanh nghiep", Guid? document = null, long? version = null)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return Service().UploadAsync(_h.TenantId, document, version, "Dieu le", file, "text/plain", bytes.Length, new MemoryStream(bytes), default);
    }

    // FN-032-01 Upload and manage document versions
    [Fact, UnitCase("FN-032-01", "UTCID01", "N", Pre = "AA of T1; 0 of 2 documents used", Input = "upload dieu-le.txt (28 bytes)",
        Return = "Document ACTIVE, source version 1, 1200 characters extracted")]
    public async Task FN032_01_UTCID01_UploadNew()
    {
        var doc = await Upload();
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, doc.Status);
        Assert.Equal(1, doc.SourceVersion);
        Assert.Equal(1200, doc.CharacterCount);
    }

    [Fact, UnitCase("FN-032-01", "UTCID02", "N", Pre = "Document version 1 exists", Input = "upload a new file for the same document",
        Return = "Source version 2 (new version replaces the old one)")]
    public async Task FN032_01_UTCID02_UploadNewVersion()
    {
        var doc = await Upload();
        var updated = await Upload("dieu-le.txt", "Dieu le sua doi nam 2026", doc.DocumentId, doc.Version);
        Assert.Equal(2, updated.SourceVersion);
    }

    [Fact, UnitCase("FN-032-01", "UTCID03", "A", Pre = "Allowed types .txt and .docx", Input = "upload bang-gia.pdf",
        Return = "Nothing stored", Exception = "BusinessException 415 KNOWLEDGE_DOCUMENT_TYPE_NOT_ALLOWED")]
    public async Task FN032_01_UTCID03_TypeNotAllowed()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_TYPE_NOT_ALLOWED", (await Fails(() => Upload("bang-gia.pdf"))).Code);

    [Fact, UnitCase("FN-032-01", "UTCID04", "B", Pre = "Limit 2 documents per association; 2 already uploaded", Input = "upload a 3rd document",
        Return = "Nothing stored", Exception = "BusinessException 409 KNOWLEDGE_DOCUMENT_LIMIT_REACHED")]
    public async Task FN032_01_UTCID04_DocumentLimit()
    {
        await Upload("a.txt");
        await Upload("b.txt");
        Assert.Equal("KNOWLEDGE_DOCUMENT_LIMIT_REACHED", (await Fails(() => Upload("c.txt"))).Code);
    }

    [Fact, UnitCase("FN-032-01", "UTCID05", "A", Pre = "Actor is AA of another association", Input = "upload to T1",
        Return = "Nothing stored", Exception = "BusinessException 403")]
    public async Task FN032_01_UTCID05_OtherAssociation()
    {
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal(403, (await Fails(() => Upload())).Status);
    }

    // FN-032-02 View, download and check document limits
    [Fact, UnitCase("FN-032-02", "UTCID01", "N", Pre = "One uploaded document", Input = "list documents",
        Return = "1 document with original file available")]
    public async Task FN032_02_UTCID01_List()
    {
        await Upload();
        Assert.True(Assert.Single(await Service().DocumentsAsync(_h.TenantId, default)).HasOriginalFile);
    }

    [Fact, UnitCase("FN-032-02", "UTCID02", "N", Pre = "Uploaded dieu-le.txt", Input = "download",
        Return = "Original bytes with text/plain")]
    public async Task FN032_02_UTCID02_Download()
    {
        var doc = await Upload();
        var file = await Service().DownloadAsync(_h.TenantId, doc.DocumentId, default);
        Assert.Equal("text/plain", file.ContentType);
        Assert.Equal("Dieu le hiep hoi doanh nghiep", Encoding.UTF8.GetString(file.Content));
    }

    [Fact, UnitCase("FN-032-02", "UTCID03", "A", Pre = "Unknown document id", Input = "download",
        Return = "No file", Exception = "BusinessException 404 KNOWLEDGE_DOCUMENT_NOT_FOUND")]
    public async Task FN032_02_UTCID03_DownloadUnknown()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_NOT_FOUND", (await Fails(() => Service().DownloadAsync(_h.TenantId, Guid.NewGuid(), default))).Code);

    [Fact, UnitCase("FN-032-02", "UTCID04", "B", Pre = "Max file size 1 MB", Input = "file of 1 MB + 1 byte",
        Return = "Rejected before upload", Exception = "BusinessException 413 KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE")]
    public void FN032_02_UTCID04_FileTooLarge()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE", Assert.Throws<BusinessException>(() => Service().ValidateUpload("Dieu le", "a.txt", 1024 * 1024 + 1)).Code);

    // FN-032-03 Activate, deactivate or permanently delete a document
    [Fact, UnitCase("FN-032-03", "UTCID01", "N", Pre = "Document ACTIVE", Input = "deactivate",
        Return = "Status INACTIVE; AI told to stop using it")]
    public async Task FN032_03_UTCID01_Deactivate()
    {
        var doc = await Upload();
        var updated = await Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version, false, default);
        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, updated.Status);
        Assert.Contains((doc.DocumentId, false), _ai.Activations);
    }

    [Fact, UnitCase("FN-032-03", "UTCID02", "N", Pre = "Document ACTIVE", Input = "delete",
        Return = "AI purged every version; row removed (frees a slot)")]
    public async Task FN032_03_UTCID02_Delete()
    {
        var doc = await Upload();
        await Service().DeleteAsync(_h.TenantId, doc.DocumentId, doc.Version, default);
        Assert.Contains(doc.DocumentId, _ai.Purged);
        Assert.Empty(_h.Store.All<AssociationKnowledgeDocument>());
    }

    [Fact, UnitCase("FN-032-03", "UTCID03", "A", Pre = "AI service unreachable", Input = "delete",
        Return = "Document kept INACTIVE, marked delete incomplete", Exception = "BusinessException 503 KNOWLEDGE_DOCUMENT_DELETE_INCOMPLETE")]
    public async Task FN032_03_UTCID03_DeleteWhenAiDown()
    {
        var doc = await Upload();
        _ai.FailPurge = true;
        Assert.Equal(AssociationKnowledgeService.DeleteIncomplete, (await Fails(() => Service().DeleteAsync(_h.TenantId, doc.DocumentId, doc.Version, default))).Code);
        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, _h.Store.All<AssociationKnowledgeDocument>().Single().Status);
    }

    [Fact, UnitCase("FN-032-03", "UTCID04", "A", Pre = "Document still PROCESSING (within 10-minute lease)", Input = "activate",
        Return = "No change", Exception = "BusinessException 409 KNOWLEDGE_DOCUMENT_NOT_READY")]
    public async Task FN032_03_UTCID04_ActivateWhileProcessing()
    {
        var doc = await Upload();
        doc.Status = KnowledgeDocumentStatus.PROCESSING;
        Assert.Equal("KNOWLEDGE_DOCUMENT_NOT_READY", (await Fails(() => Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version, true, default))).Code);
    }

    // FN-032-04 Configure the association assistant messages
    [Fact, UnitCase("FN-032-04", "UTCID01", "N", Pre = "No association policy (platform default applies)", Input = "get policy",
        Return = "Platform disclaimer; Inherited=true")]
    public async Task FN032_04_UTCID01_InheritedDefault()
    {
        var policy = await Service().PolicyAsync(_h.TenantId, null, default);
        Assert.True(policy.Inherited);
        Assert.Equal("Thong tin chi mang tinh tham khao.", policy.Disclaimer);
    }

    [Fact, UnitCase("FN-032-04", "UTCID02", "N", Pre = "AA of T1", Input = "disclaimer='Tham khao, khong thay the tu van'; noEvidence null",
        Return = "Own policy saved; no-evidence message falls back to platform default")]
    public async Task FN032_04_UTCID02_SaveOwnPolicy()
    {
        var view = await Service().SavePolicyAsync(_h.TenantId, new AiPolicyInput { Disclaimer = " Tham khao, khong thay the tu van " }, default);
        Assert.False(view.Inherited);
        Assert.Equal("Tham khao, khong thay the tu van", view.Disclaimer);
        Assert.Equal("Chua co du lieu de tra loi.", view.NoEvidenceMessage);
    }

    [Fact, UnitCase("FN-032-04", "UTCID03", "A", Pre = "Business member without ACTIVE membership in T1", Input = "read T1 assistant policy",
        Return = "No data", Exception = "BusinessException 403 MEMBERSHIP_NOT_ACTIVE")]
    public async Task FN032_04_UTCID03_InactiveMemberCannotRead()
    {
        var company = _h.ApprovedCompany();
        _h.Member(company.CompanyId, MembershipStatus.EXPIRED);
        Assert.Equal("MEMBERSHIP_NOT_ACTIVE", (await Fails(() => Service().PolicyAsync(_h.TenantId, company.CompanyId, default))).Code);
    }

    [Fact, UnitCase("FN-032-04", "UTCID04", "A", Pre = "Platform policy not configured", Input = "resolve policy",
        Return = "No data", Exception = "BusinessException 503 AI_POLICY_NOT_CONFIGURED")]
    public async Task FN032_04_UTCID04_PlatformPolicyMissing()
    {
        _h.Store.Remove(_h.Store.All<AssociationAiPolicy>().Single());
        Assert.Equal("AI_POLICY_NOT_CONFIGURED", (await Fails(() => Service().PolicyAsync(_h.TenantId, null, default))).Code);
    }
}
