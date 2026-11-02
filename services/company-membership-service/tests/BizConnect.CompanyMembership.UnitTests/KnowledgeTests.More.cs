using System.Text;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

/// <summary>Additional FN-031 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class KnowledgeTests
{
    // FN-031-01
    [Fact, UnitCase("FN-031-01", "UTCID06", "B", Pre = "Document version N", Input = "upload a new file with version N+1 (stale)",
        Return = "Source version stays 1", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN031_01_UTCID06_NewVersionStale()
    {
        var doc = await Upload();
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => Upload(document: doc.DocumentId, version: doc.Version + 1))).Code);
        Assert.Equal(1, doc.SourceVersion);
    }

    [Fact, UnitCase("FN-031-01", "UTCID07", "A", Pre = "Document id unknown", Input = "upload a new version for it",
        Return = "Nothing stored", Exception = "BusinessException 404 KNOWLEDGE_DOCUMENT_NOT_FOUND")]
    public async Task FN031_01_UTCID07_NewVersionUnknown()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_NOT_FOUND", (await Fails(() => Upload(document: Guid.NewGuid(), version: 1))).Code);

    [Fact, UnitCase("FN-031-01", "UTCID08", "A", Pre = "Declared size 33 bytes", Input = "stream actually holds 28 bytes",
        Return = "Nothing stored", Exception = "BusinessException 400 KNOWLEDGE_DOCUMENT_INVALID")]
    public async Task FN031_01_UTCID08_DeclaredSizeMismatch()
    {
        var bytes = Encoding.UTF8.GetBytes("Dieu le hiep hoi doanh nghiep");
        Assert.Equal("KNOWLEDGE_DOCUMENT_INVALID", (await Fails(() => Service().UploadAsync(_h.TenantId, null, null, "Dieu le", "dieu-le.txt", "text/plain",
            bytes.Length + 5, new MemoryStream(bytes), default))).Code);
        Assert.Empty(_h.Store.All<AssociationKnowledgeDocument>());
    }

    [Fact, UnitCase("FN-031-01", "UTCID09", "A", Pre = "Document PROCESSING, lease of 10 minutes not expired", Input = "upload a new version",
        Return = "Rejected", Exception = "BusinessException 409 KNOWLEDGE_DOCUMENT_PROCESSING")]
    public async Task FN031_01_UTCID09_NewVersionWhileProcessing()
    {
        var doc = await Upload();
        doc.Status = KnowledgeDocumentStatus.PROCESSING;
        Assert.Equal("KNOWLEDGE_DOCUMENT_PROCESSING", (await Fails(() => Upload(document: doc.DocumentId, version: doc.Version))).Code);
    }

    [Fact, UnitCase("FN-031-01", "UTCID10", "B", Pre = "Limit 2 documents reached", Input = "upload a new version of an existing document",
        Return = "Accepted (new versions do not use a slot)")]
    public async Task FN031_01_UTCID10_NewVersionAtLimit()
    {
        var first = await Upload("a.txt");
        await Upload("b.txt");
        Assert.Equal(2, (await Upload("a.txt", "Ban sua doi", first.DocumentId, first.Version)).SourceVersion);
    }

    // FN-031-02
    [Fact, UnitCase("FN-031-02", "UTCID05", "N", Pre = "Uploaded quy-che.docx", Input = "download",
        Return = "Content type is the Word document type")]
    public async Task FN031_02_UTCID05_DownloadDocx()
    {
        var doc = await Upload("quy-che.docx");
        Assert.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", (await Service().DownloadAsync(_h.TenantId, doc.DocumentId, default)).ContentType);
    }

    [Fact, UnitCase("FN-031-02", "UTCID06", "A", Pre = "Original file no longer stored", Input = "download",
        Return = "No file", Exception = "BusinessException 409 KNOWLEDGE_DOCUMENT_ORIGINAL_UNAVAILABLE")]
    public async Task FN031_02_UTCID06_OriginalUnavailable()
    {
        var doc = await Upload();
        doc.OriginalFileContent = null;
        Assert.Equal("KNOWLEDGE_DOCUMENT_ORIGINAL_UNAVAILABLE", (await Fails(() => Service().DownloadAsync(_h.TenantId, doc.DocumentId, default))).Code);
    }

    [Fact, UnitCase("FN-031-02", "UTCID07", "A", Pre = "Actor is AA of another association", Input = "download a T1 document",
        Return = "No file", Exception = "BusinessException 403 ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN031_02_UTCID07_DownloadOtherAssociation()
    {
        var doc = await Upload();
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Fails(() => Service().DownloadAsync(_h.TenantId, doc.DocumentId, default))).Code);
    }

    [Fact, UnitCase("FN-031-02", "UTCID08", "N", Pre = "a.txt uploaded at T0, b.txt at T0+1h", Input = "list documents",
        Return = "Newest first: b.txt, a.txt")]
    public async Task FN031_02_UTCID08_ListNewestFirst()
    {
        await Upload("a.txt");
        _h.Clock.Now = _h.T0.AddHours(1);
        await Upload("b.txt");
        Assert.Equal(["b.txt", "a.txt"], (await Service().DocumentsAsync(_h.TenantId, default)).Select(x => x.OriginalFileName));
    }

    [Fact, UnitCase("FN-031-02", "UTCID09", "A", Pre = "Title required, max 256", Input = "title='   '",
        Return = "Rejected", Exception = "BusinessException 400 KNOWLEDGE_DOCUMENT_INVALID")]
    public void FN031_02_UTCID09_BlankTitle()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_INVALID", Assert.Throws<BusinessException>(() => Service().ValidateUpload("   ", "a.txt", 10)).Code);

    [Fact, UnitCase("FN-031-02", "UTCID10", "A", Pre = "File name must not contain a path", Input = "filename='../a.txt'",
        Return = "Rejected", Exception = "BusinessException 415 KNOWLEDGE_DOCUMENT_TYPE_NOT_ALLOWED")]
    public void FN031_02_UTCID10_PathInFileName()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_TYPE_NOT_ALLOWED", Assert.Throws<BusinessException>(() => Service().ValidateUpload("Dieu le", "../a.txt", 10)).Code);

    [Fact, UnitCase("FN-031-02", "UTCID11", "B", Pre = "Max file size 1 MB", Input = "file of exactly 1 MB",
        Return = "Accepted")]
    public void FN031_02_UTCID11_ExactlyMaxSize()
        => Assert.Null(Record.Exception(() => Service().ValidateUpload("Dieu le", "a.txt", 1024 * 1024)));

    [Fact, UnitCase("FN-031-02", "UTCID12", "B", Pre = "File must not be empty", Input = "bytes=0",
        Return = "Rejected", Exception = "BusinessException 413 KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE")]
    public void FN031_02_UTCID12_EmptyFile()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE", Assert.Throws<BusinessException>(() => Service().ValidateUpload("Dieu le", "a.txt", 0)).Code);

    // FN-031-03
    [Fact, UnitCase("FN-031-03", "UTCID05", "N", Pre = "Document INACTIVE", Input = "activate",
        Return = "Status ACTIVE; AI told to use it again")]
    public async Task FN031_03_UTCID05_Activate()
    {
        var doc = await Upload();
        var inactive = await Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version, false, default);
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, (await Service().SetActiveAsync(_h.TenantId, doc.DocumentId, inactive.Version, true, default)).Status);
        Assert.Contains((doc.DocumentId, true), _ai.Activations);
    }

    [Fact, UnitCase("FN-031-03", "UTCID06", "B", Pre = "Document version N", Input = "deactivate with version N+1",
        Return = "Status ACTIVE", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN031_03_UTCID06_SetActiveStale()
    {
        var doc = await Upload();
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version + 1, false, default))).Code);
        Assert.Empty(_ai.Activations);
    }

    [Fact, UnitCase("FN-031-03", "UTCID07", "A", Pre = "Document id unknown", Input = "deactivate",
        Return = "No data", Exception = "BusinessException 404 KNOWLEDGE_DOCUMENT_NOT_FOUND")]
    public async Task FN031_03_UTCID07_SetActiveUnknown()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_NOT_FOUND", (await Fails(() => Service().SetActiveAsync(_h.TenantId, Guid.NewGuid(), 1, false, default))).Code);

    [Fact, UnitCase("FN-031-03", "UTCID08", "A", Pre = "Earlier delete left the document marked incomplete", Input = "activate",
        Return = "Status INACTIVE", Exception = "BusinessException 409 KNOWLEDGE_DOCUMENT_DELETING")]
    public async Task FN031_03_UTCID08_ActivateWhileDeleting()
    {
        var doc = await Upload();
        doc.Status = KnowledgeDocumentStatus.INACTIVE;
        doc.FailureCode = AssociationKnowledgeService.DeleteIncomplete;
        Assert.Equal("KNOWLEDGE_DOCUMENT_DELETING", (await Fails(() => Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version, true, default))).Code);
    }

    [Fact, UnitCase("FN-031-03", "UTCID09", "B", Pre = "Document FAILED during ingestion", Input = "deactivate",
        Return = "Status INACTIVE (a failed document may be switched off)")]
    public async Task FN031_03_UTCID09_DeactivateFailed()
    {
        var doc = await Upload();
        doc.Status = KnowledgeDocumentStatus.FAILED;
        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, (await Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version, false, default)).Status);
    }

    [Fact, UnitCase("FN-031-03", "UTCID10", "A", Pre = "Document FAILED during ingestion", Input = "activate",
        Return = "Status FAILED", Exception = "BusinessException 409 KNOWLEDGE_DOCUMENT_NOT_READY")]
    public async Task FN031_03_UTCID10_ActivateFailed()
    {
        var doc = await Upload();
        doc.Status = KnowledgeDocumentStatus.FAILED;
        Assert.Equal("KNOWLEDGE_DOCUMENT_NOT_READY", (await Fails(() => Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version, true, default))).Code);
    }

    [Fact, UnitCase("FN-031-03", "UTCID11", "A", Pre = "Actor is AA of another association", Input = "deactivate a T1 document",
        Return = "Status ACTIVE", Exception = "BusinessException 403 ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN031_03_UTCID11_SetActiveOtherAssociation()
    {
        var doc = await Upload();
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Fails(() => Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version, false, default))).Code);
    }

    [Fact, UnitCase("FN-031-03", "UTCID12", "B", Pre = "Document version N", Input = "delete with version N+1",
        Return = "Document kept ACTIVE; AI not called", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN031_03_UTCID12_DeleteStale()
    {
        var doc = await Upload();
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => Service().DeleteAsync(_h.TenantId, doc.DocumentId, doc.Version + 1, default))).Code);
        Assert.Empty(_ai.Purged);
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, doc.Status);
    }

    [Fact, UnitCase("FN-031-03", "UTCID13", "A", Pre = "Document id unknown", Input = "delete",
        Return = "No data", Exception = "BusinessException 404 KNOWLEDGE_DOCUMENT_NOT_FOUND")]
    public async Task FN031_03_UTCID13_DeleteUnknown()
        => Assert.Equal("KNOWLEDGE_DOCUMENT_NOT_FOUND", (await Fails(() => Service().DeleteAsync(_h.TenantId, Guid.NewGuid(), 1, default))).Code);

    [Fact, UnitCase("FN-031-03", "UTCID14", "A", Pre = "Document PROCESSING within the 10-minute lease", Input = "delete",
        Return = "Document kept", Exception = "BusinessException 409 KNOWLEDGE_DOCUMENT_PROCESSING")]
    public async Task FN031_03_UTCID14_DeleteWhileProcessing()
    {
        var doc = await Upload();
        doc.Status = KnowledgeDocumentStatus.PROCESSING;
        Assert.Equal("KNOWLEDGE_DOCUMENT_PROCESSING", (await Fails(() => Service().DeleteAsync(_h.TenantId, doc.DocumentId, doc.Version, default))).Code);
    }

    [Fact, UnitCase("FN-031-03", "UTCID15", "B", Pre = "Document stuck PROCESSING since T0; lease 10 minutes", Input = "delete at T0+10min",
        Return = "Deleted (lease expired)")]
    public async Task FN031_03_UTCID15_DeleteAfterLease()
    {
        var doc = await Upload();
        doc.Status = KnowledgeDocumentStatus.PROCESSING;
        _h.Clock.Now = _h.T0.AddMinutes(10);
        await Service().DeleteAsync(_h.TenantId, doc.DocumentId, doc.Version, default);
        Assert.Empty(_h.Store.All<AssociationKnowledgeDocument>());
    }

    [Fact, UnitCase("FN-031-03", "UTCID16", "N", Pre = "Earlier delete incomplete because AI was down; AI back", Input = "delete again",
        Return = "Purged and removed")]
    public async Task FN031_03_UTCID16_RetryDelete()
    {
        var doc = await Upload();
        _ai.FailPurge = true;
        await Fails(() => Service().DeleteAsync(_h.TenantId, doc.DocumentId, doc.Version, default));
        _ai.FailPurge = false;
        await Service().DeleteAsync(_h.TenantId, doc.DocumentId, _h.Store.All<AssociationKnowledgeDocument>().Single().Version, default);
        Assert.Empty(_h.Store.All<AssociationKnowledgeDocument>());
    }

    [Fact, UnitCase("FN-031-03", "UTCID17", "A", Pre = "Actor is AA of another association", Input = "delete a T1 document",
        Return = "Document kept; AI not called", Exception = "BusinessException 403 ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN031_03_UTCID17_DeleteOtherAssociation()
    {
        var doc = await Upload();
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Fails(() => Service().DeleteAsync(_h.TenantId, doc.DocumentId, doc.Version, default))).Code);
        Assert.Empty(_ai.Purged);
    }

    [Fact, UnitCase("FN-031-03", "UTCID18", "N", Pre = "Document ACTIVE", Input = "activate again",
        Return = "Status ACTIVE (no-op state change)")]
    public async Task FN031_03_UTCID18_ActivateActive()
    {
        var doc = await Upload();
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, (await Service().SetActiveAsync(_h.TenantId, doc.DocumentId, doc.Version, true, default)).Status);
    }
}
