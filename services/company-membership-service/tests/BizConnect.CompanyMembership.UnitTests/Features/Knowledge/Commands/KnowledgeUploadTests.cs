using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands;

// FN-031-01 Upload and manage document versions
public sealed class KnowledgeUploadTests
{
    private readonly KnowledgeWorld _w = new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _w.Store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    private Task<KnowledgeDocumentView> Upload(long? length = null, Guid? id = null, long? version = null) =>
        new KnowledgeUploadCommandHandler(Actions(), _w.Store, _w.Actor, Client(), KnowledgeWorld.Options, _w.Clock, _w.Store).Handle(new(TestData.TenantId, id, version, "Member guide", "guide.txt", "text/plain", length ?? Content.Length, new MemoryStream(Content)), default);

    [Fact, UnitCase("FN-031-01", "UTCID01", "N", Pre = "AA with knowledge permission", Input = "Upload a document",
        Return = "Exact file kept; indexed version 1 ACTIVE", Exception = "None")]
    public async Task FN031_01_UTCID01_RetainsExactFileAndActivatesIndexedVersion()
    {
        var result = await Upload();

        Assert.Equal((KnowledgeDocumentStatus.ACTIVE, 1, true), (result.Status, result.SourceVersion, result.HasOriginalFile));
        Assert.Equal(Content, _w.Store.Rows<AssociationKnowledgeDocument>().Single().OriginalFileContent);
        Assert.Equal(Content, Assert.Single(Client().Uploads).Bytes);
        Assert.Equal(2, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-01", "UTCID02", "A", Pre = "AA uploads a knowledge document", Input = "Declared length 1 byte but the stream is longer",
        Return = "No upload or metadata stored", Exception = "BusinessException 400 KNOWLEDGE_DOCUMENT_INVALID")]
    public async Task FN031_01_UTCID02_ActualStreamMustMatchDeclaredLength()
    {
        await Expect.Failure(() => Upload(1), "KNOWLEDGE_DOCUMENT_INVALID");
        Assert.Empty(_w.Store.Rows<AssociationKnowledgeDocument>());
        Assert.Empty(Client().Uploads);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-01", "UTCID05", "B", Pre = "Three documents already stored; limit three", Input = "Fourth document",
        Return = "No extra row or AI call", Exception = "BusinessException:409")]
    public async Task FN031_01_UTCID05_TenantDocumentLimitPreventsAiUpload()
    {
        for (var i = 0; i < 3; i++)
            Seed();

        await Expect.Failure(() => Upload(), "KNOWLEDGE_DOCUMENT_LIMIT_REACHED");
        Assert.Equal(3, _w.Store.Rows<AssociationKnowledgeDocument>().Count());
        Assert.Empty(Client().Uploads);
    }

    [Fact, UnitCase("FN-031-01", "UTCID03", "A", Pre = "AI ingestion unavailable", Input = "Upload a document",
        Return = "Original file kept; document FAILED with AI_DOCUMENT_SYNC_UNAVAILABLE", Exception = "BusinessException 503")]
    public async Task FN031_01_UTCID03_AiFailureMarksRetainedFileAsFailed()
    {
        Client().Failure = new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE");

        var error = await Assert.ThrowsAsync<BusinessException>(() => Upload());

        Assert.Equal(503, error.Status);
        var row = Assert.Single(_w.Store.Rows<AssociationKnowledgeDocument>());

        Assert.Equal((KnowledgeDocumentStatus.FAILED, "AI_DOCUMENT_SYNC_UNAVAILABLE"), (row.Status, row.FailureCode));
        Assert.Equal(Content, row.OriginalFileContent);
    }

    [Fact, UnitCase("FN-031-01", "UTCID04", "A", Pre = "Knowledge document at version 2", Input = "Replace it with version 1",
        Return = "Original kept; nothing sent to AI", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN031_01_UTCID04_StaleReplacementCannotOverwriteOriginal()
    {
        var row = Seed();

        await Expect.Failure(() => Upload(id: row.DocumentId, version: 1), "CONCURRENCY_CONFLICT");
        Assert.Equal(Content, _w.Store.Rows<AssociationKnowledgeDocument>().Single().OriginalFileContent);
        Assert.Empty(Client().Uploads);
        Assert.Equal(0, _w.Store.Saves);
    }

}
