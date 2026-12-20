using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands.KnowledgeUpload;

public sealed class KnowledgeUploadCommandHandlerTests
{
    private readonly KnowledgeWorld _w = new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _w.Store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    private Task<KnowledgeDocumentView> Upload(long? length = null, Guid? id = null, long? version = null) =>
        new KnowledgeUploadCommandHandler(Actions(), _w.Store, _w.Actor, Client(), KnowledgeWorld.Options, _w.Clock, _w.Store).Handle(new(TestData.TenantId, id, version, "Member guide", "guide.txt", "text/plain", length ?? Content.Length, new MemoryStream(Content)), default);

    [Fact]
    public async Task RetainsExactFileAndActivatesIndexedVersion()
    {
        var result = await Upload();

        Assert.Equal((KnowledgeDocumentStatus.ACTIVE, 1, true), (result.Status, result.SourceVersion, result.HasOriginalFile));
        Assert.Equal(Content, _w.Store.Rows<AssociationKnowledgeDocument>().Single().OriginalFileContent);
        Assert.Equal(Content, Assert.Single(Client().Uploads).Bytes);
        Assert.Equal(2, _w.Store.Saves);
    }

    [Fact]
    public async Task AcceptsTenMiBAndRejectsOneExtraByteBeforeIndexing()
    {
        const int limit = 10 * 1024 * 1024;
        var options = KnowledgeWorld.Options with { MaxFileBytes = limit };
        var actions = new AssociationKnowledgeActions(_w.Store, _w.Actor, Client(), options, _w.Clock, _w.Store, Client());
        var handler = new KnowledgeUploadCommandHandler(actions, _w.Store, _w.Actor, Client(), options, _w.Clock, _w.Store);
        Task<KnowledgeDocumentView> Send(int size) => handler.Handle(new(TestData.TenantId, null, null,
            "Member guide", "guide.txt", "text/plain", size, new MemoryStream(new byte[size])), default);

        await Expect.Failure(() => Send(limit + 1), "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE");
        await Send(limit);
        Assert.Equal(limit, Assert.Single(Client().Uploads).Bytes.Length);
    }

    [Fact]
    public async Task ActualStreamMustMatchDeclaredLength()
    {
        await Expect.Failure(() => Upload(1), "KNOWLEDGE_DOCUMENT_INVALID");
        Assert.Empty(_w.Store.Rows<AssociationKnowledgeDocument>());
        Assert.Empty(Client().Uploads);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task TenantDocumentLimitPreventsAiUpload()
    {
        for (var i = 0; i < 3; i++)
            Seed();

        await Expect.Failure(() => Upload(), "KNOWLEDGE_DOCUMENT_LIMIT_REACHED");
        Assert.Equal(3, _w.Store.Rows<AssociationKnowledgeDocument>().Count());
        Assert.Empty(Client().Uploads);
    }

    [Fact]
    public async Task AiFailureMarksRetainedFileAsFailed()
    {
        Client().UploadFailure = new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE");

        var error = await Assert.ThrowsAsync<BusinessException>(() => Upload());

        Assert.Equal(503, error.Status);
        var row = Assert.Single(_w.Store.Rows<AssociationKnowledgeDocument>());

        Assert.Equal((KnowledgeDocumentStatus.FAILED, "AI_DOCUMENT_SYNC_UNAVAILABLE"), (row.Status, row.FailureCode));
        Assert.Equal(Content, row.OriginalFileContent);
    }

    [Fact]
    public async Task StaleReplacementCannotOverwriteOriginal()
    {
        var row = Seed();

        await Expect.Failure(() => Upload(id: row.DocumentId, version: 1), "CONCURRENCY_CONFLICT");
        Assert.Equal(Content, _w.Store.Rows<AssociationKnowledgeDocument>().Single().OriginalFileContent);
        Assert.Empty(Client().Uploads);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task UnreadableNewDocumentIsRejectedBeforeAnyDocumentIsSavedOrIndexed()
    {
        Client().Failure = new BusinessException(422, "AI_DOCUMENT_INVALID_ENCODING");
        await Expect.Failure(() => Upload(), "AI_DOCUMENT_INVALID_ENCODING");
        Assert.Empty(_w.Store.Rows<AssociationKnowledgeDocument>());
        Assert.Empty(Client().Uploads);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task UnreadableReplacementDoesNotOverwriteTheActiveOriginalOrVersion()
    {
        var row = Seed();
        Client().Failure = new BusinessException(422, "AI_DOCUMENT_INVALID_ENCODING");
        await Expect.Failure(() => Upload(id: row.DocumentId, version: row.Version), "AI_DOCUMENT_INVALID_ENCODING");
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, row.Status);
        Assert.Equal(2, row.Version);
        Assert.Equal(Content, row.OriginalFileContent);
        Assert.Empty(Client().Uploads);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task UnavailablePreviewCannotOverwriteAnActiveDocument()
    {
        var row = Seed();
        Client().Failure = new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE");
        await Expect.Failure(() => Upload(id: row.DocumentId, version: row.Version), "AI_DOCUMENT_SYNC_UNAVAILABLE");
        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, row.Status);
        Assert.Equal(2, row.Version);
        Assert.Equal(Content, row.OriginalFileContent);
        Assert.Empty(Client().Uploads);
        Assert.Equal(0, _w.Store.Saves);
    }

}
