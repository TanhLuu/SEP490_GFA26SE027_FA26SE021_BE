using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands.KnowledgeDelete;

public sealed class KnowledgeDeleteCommandHandlerTests
{
    private readonly KnowledgeWorld _w = new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _w.Store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    private Task Delete(AssociationKnowledgeDocument row) =>
        new KnowledgeDeleteCommandHandler(_w.Store, _w.Actor, Client(), KnowledgeWorld.Options, _w.Clock).Handle(new(TestData.TenantId, row.DocumentId, row.Version), default);

    [Fact]
    public async Task FailedPurgeRetainsInactiveRetryableDocument()
    {
        var row = Seed();
        Client().Failure = new BusinessException(503, "AI_UNAVAILABLE");

        var error = await Assert.ThrowsAsync<BusinessException>(() => Delete(row));

        Assert.Equal(AssociationKnowledgeActions.DeleteIncomplete, error.Code);
        var saved = _w.Store.Rows<AssociationKnowledgeDocument>().Single();

        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, saved.Status);
        Assert.Equal(AssociationKnowledgeActions.DeleteIncomplete, saved.FailureCode);
        Assert.Equal(Content, saved.OriginalFileContent);
        Assert.Empty(_w.Store.Removed);
    }

    [Fact]
    public async Task ProcessingLeasePreventsConcurrentDeletion()
    {
        var row = Seed(KnowledgeDocumentStatus.PROCESSING);
        row.UpdatedAt = TestData.Now;

        await Expect.Failure(() => Delete(row), "KNOWLEDGE_DOCUMENT_PROCESSING");
        Assert.Empty(Client().Purges);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task OtherAssociationCannotDelete()
    {
        var row = Seed();
        _w.Actor.Tenant = Guid.NewGuid();

        await Expect.Failure(() => Delete(row), "ASSOCIATION_ADMIN_REQUIRED", 403);
        Assert.Empty(Client().Purges);
        Assert.Single(_w.Store.Rows<AssociationKnowledgeDocument>());
    }

    [Fact]
    public async Task UnknownDocumentIsNotFound()
    {
        Seed();

        await Expect.Failure(() => new KnowledgeDeleteCommandHandler(_w.Store, _w.Actor, Client(), KnowledgeWorld.Options, _w.Clock)
            .Handle(new(TestData.TenantId, Guid.NewGuid(), 2), default), "KNOWLEDGE_DOCUMENT_NOT_FOUND", 404);
        Assert.Empty(Client().Purges);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task ExpiredProcessingLeaseAllowsDeletion()
    {
        var row = Seed(KnowledgeDocumentStatus.PROCESSING);
        row.UpdatedAt = TestData.Now - KnowledgeWorld.Options.ProcessingLease;

        await Delete(row);

        Assert.Single(Client().Purges);
        Assert.Empty(_w.Store.Rows<AssociationKnowledgeDocument>());
    }
}
