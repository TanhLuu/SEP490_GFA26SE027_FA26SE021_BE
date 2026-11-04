using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeDelete;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands;

// FN-031-03 Activate, deactivate or permanently delete a document
public sealed class KnowledgeDeleteTests
{
    private readonly KnowledgeWorld _w = new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _w.Store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    private Task Delete(AssociationKnowledgeDocument row) =>
        new KnowledgeDeleteCommandHandler(Actions(), _w.Store, _w.Actor, Client(), KnowledgeWorld.Options, _w.Clock).Handle(new(TestData.TenantId, row.DocumentId, row.Version), default);

    [Fact, UnitCase("FN-031-03", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_03_UTCID01_PurgesAiVersionsBeforeRemovingSourceRow()
    {
        var row = Seed();

        await Delete(row);

        Assert.Equal((TestData.TenantId, row.DocumentId), Assert.Single(Client().Purges));
        Assert.Empty(_w.Store.Rows<AssociationKnowledgeDocument>());
        Assert.Single(_w.Store.Removed);
        Assert.Equal(2, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-03", "UTCID02", "A", Pre = "AI purge unavailable", Input = "Valid request",
        Return = "Retryable inactive document; original retained", Exception = "BusinessException:503")]
    public async Task FN031_03_UTCID02_FailedPurgeRetainsInactiveRetryableDocument()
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

    [Fact, UnitCase("FN-031-03", "UTCID03", "A", Pre = "Document still under processing lease", Input = "Valid request",
        Return = "No deletion or purge", Exception = "BusinessException:409")]
    public async Task FN031_03_UTCID03_ProcessingLeasePreventsConcurrentDeletion()
    {
        var row = Seed(KnowledgeDocumentStatus.PROCESSING);
        row.UpdatedAt = TestData.Now;

        await Expect.Failure(() => Delete(row), "KNOWLEDGE_DOCUMENT_PROCESSING");
        Assert.Empty(Client().Purges);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-03", "UTCID07", "A", Pre = "Caller administers another association", Input = "Delete this association's document",
        Return = "No purge or deletion", Exception = "BusinessException:403 ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN031_03_UTCID07_OtherAssociationCannotDelete()
    {
        var row = Seed();
        _w.Actor.Tenant = Guid.NewGuid();

        await Expect.Failure(() => Delete(row), "ASSOCIATION_ADMIN_REQUIRED", 403);
        Assert.Empty(Client().Purges);
        Assert.Single(_w.Store.Rows<AssociationKnowledgeDocument>());
    }

    [Fact, UnitCase("FN-031-03", "UTCID08", "A", Pre = "Association has one document", Input = "Unknown document id",
        Return = "No purge", Exception = "BusinessException:404 KNOWLEDGE_DOCUMENT_NOT_FOUND")]
    public async Task FN031_03_UTCID08_UnknownDocumentIsNotFound()
    {
        Seed();

        await Expect.Failure(() => new KnowledgeDeleteCommandHandler(Actions(), _w.Store, _w.Actor, Client(), KnowledgeWorld.Options, _w.Clock)
            .Handle(new(TestData.TenantId, Guid.NewGuid(), 2), default), "KNOWLEDGE_DOCUMENT_NOT_FOUND", 404);
        Assert.Empty(Client().Purges);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-03", "UTCID09", "B", Pre = "PROCESSING document whose 3-minute lease has just expired", Input = "Delete",
        Return = "AI purged and source row removed", Exception = "None")]
    public async Task FN031_03_UTCID09_ExpiredProcessingLeaseAllowsDeletion()
    {
        var row = Seed(KnowledgeDocumentStatus.PROCESSING);
        row.UpdatedAt = TestData.Now - KnowledgeWorld.Options.ProcessingLease;

        await Delete(row);

        Assert.Single(Client().Purges);
        Assert.Empty(_w.Store.Rows<AssociationKnowledgeDocument>());
    }
}
