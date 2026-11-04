using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands;

// FN-031-03 Activate, deactivate or permanently delete a document
public sealed class KnowledgeSetActiveTests
{
    private readonly KnowledgeWorld _w = new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _w.Store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    private Task<KnowledgeDocumentView> Save(AssociationKnowledgeDocument row, long? version = null) =>
        new KnowledgeSetActiveCommandHandler(Actions(), _w.Store, _w.Actor, Client(), _w.Clock).Handle(new(TestData.TenantId, row.DocumentId, version ?? row.Version, false), default);

    [Fact, UnitCase("FN-031-03", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_03_UTCID04_DeactivatesIndexedVersionAfterAiAcknowledges()
    {
        var row = Seed();

        var result = await Save(row);

        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, result.Status);
        Assert.Equal((TestData.TenantId, row.DocumentId, 1, false), Assert.Single(Client().Activations));
        Assert.Equal(Content, _w.Store.Rows<AssociationKnowledgeDocument>().Single().OriginalFileContent);
        Assert.Equal(2, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-03", "UTCID05", "A", Pre = "Indexed active document; AI unavailable", Input = "Deactivate",
        Return = "Confirmed active state and binary retained", Exception = "BusinessException:503")]
    public async Task FN031_03_UTCID05_AiFailureRestoresLastConfirmedState()
    {
        var row = Seed();
        Client().Failure = new BusinessException(503, "AI_DOCUMENT_SYNC_UNAVAILABLE");

        await Assert.ThrowsAsync<BusinessException>(() => Save(row));
        var saved = _w.Store.Rows<AssociationKnowledgeDocument>().Single();

        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, saved.Status);
        Assert.Equal("AI_DOCUMENT_SYNC_UNAVAILABLE", saved.FailureCode);
        Assert.Equal(1, saved.SourceVersion);
        Assert.Equal(Content, saved.OriginalFileContent);
    }

    [Fact, UnitCase("FN-031-03", "UTCID06", "A", Pre = "Valid stored state", Input = "Old metadata version",
        Return = "No AI state change", Exception = "BusinessException:409")]
    public async Task FN031_03_UTCID06_StaleDecisionDoesNotCallAi()
    {
        var row = Seed();

        await Expect.Failure(() => Save(row, 1), "CONCURRENCY_CONFLICT");
        Assert.Empty(Client().Activations);
        Assert.Equal(0, _w.Store.Saves);
    }

    private Task<KnowledgeDocumentView> Activate(AssociationKnowledgeDocument row) =>
        new KnowledgeSetActiveCommandHandler(Actions(), _w.Store, _w.Actor, Client(), _w.Clock).Handle(new(TestData.TenantId, row.DocumentId, row.Version, true), default);

    [Fact, UnitCase("FN-031-03", "UTCID10", "N", Pre = "Indexed INACTIVE document", Input = "Activate",
        Return = "ACTIVE after AI acknowledges the same source version", Exception = "None")]
    public async Task FN031_03_UTCID10_ActivatesInactiveDocument()
    {
        var row = Seed(KnowledgeDocumentStatus.INACTIVE);

        var result = await Activate(row);

        Assert.Equal(KnowledgeDocumentStatus.ACTIVE, result.Status);
        Assert.Equal((TestData.TenantId, row.DocumentId, 1, true), Assert.Single(Client().Activations));
        Assert.Null(_w.Store.Rows<AssociationKnowledgeDocument>().Single().FailureCode);
    }

    [Fact, UnitCase("FN-031-03", "UTCID11", "A", Pre = "Document FAILED during indexing", Input = "Activate",
        Return = "No AI call; status unchanged", Exception = "BusinessException:409 KNOWLEDGE_DOCUMENT_NOT_READY")]
    public async Task FN031_03_UTCID11_FailedDocumentCannotBeActivated()
    {
        var row = Seed(KnowledgeDocumentStatus.FAILED);

        await Expect.Failure(() => Activate(row), "KNOWLEDGE_DOCUMENT_NOT_READY", 409);
        Assert.Empty(Client().Activations);
        Assert.Equal(KnowledgeDocumentStatus.FAILED, row.Status);
    }

    [Fact, UnitCase("FN-031-03", "UTCID12", "A", Pre = "Document has an unfinished deletion", Input = "Activate",
        Return = "No AI call", Exception = "BusinessException:409 KNOWLEDGE_DOCUMENT_DELETING")]
    public async Task FN031_03_UTCID12_DocumentBeingDeletedCannotBeActivated()
    {
        var row = Seed(KnowledgeDocumentStatus.INACTIVE);
        row.FailureCode = AssociationKnowledgeActions.DeleteIncomplete;

        await Expect.Failure(() => Activate(row), "KNOWLEDGE_DOCUMENT_DELETING", 409);
        Assert.Empty(Client().Activations);
        Assert.Equal(0, _w.Store.Saves);
    }
}
