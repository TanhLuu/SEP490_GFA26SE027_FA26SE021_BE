using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands.KnowledgeSetActive;

public sealed class KnowledgeSetActiveCommandHandlerTests
{
    private readonly KnowledgeWorld _w = new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private FakeKnowledge Client() => _client ??= new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store, _w.Actor, Client(), KnowledgeWorld.Options, _w.Clock, _w.Store, Client());
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status = KnowledgeDocumentStatus.ACTIVE) =>
        _w.Store.Seed(new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = TestData.TenantId, Title = "Member guide", OriginalFileName = "guide.txt", OriginalFileContent = Content, DetectedFileType = "txt", CharacterCount = Content.Length, PageCount = 1, SourceVersion = 1, Status = status, UploadedBy = TestData.AccountId, CreatedAt = TestData.Now.AddDays(-1), UpdatedAt = TestData.Now.AddDays(-1), Version = 2 });

    private Task<KnowledgeDocumentView> Save(AssociationKnowledgeDocument row, long? version = null) =>
        new KnowledgeSetActiveCommandHandler(Actions(), _w.Store, _w.Actor, Client(), _w.Clock).Handle(new(TestData.TenantId, row.DocumentId, version ?? row.Version, false), default);

    private Task<KnowledgeDocumentView> Activate(AssociationKnowledgeDocument row) =>
        new KnowledgeSetActiveCommandHandler(Actions(), _w.Store, _w.Actor, Client(), _w.Clock).Handle(new(TestData.TenantId, row.DocumentId, row.Version, true), default);

    [Fact]
    public async Task DeactivatesIndexedVersionAfterAiAcknowledges()
    {
        var row = Seed();

        var result = await Save(row);

        Assert.Equal(KnowledgeDocumentStatus.INACTIVE, result.Status);
        Assert.Equal((TestData.TenantId, row.DocumentId, 1, false), Assert.Single(Client().Activations));
        Assert.Equal(Content, _w.Store.Rows<AssociationKnowledgeDocument>().Single().OriginalFileContent);
        Assert.Equal(2, _w.Store.Saves);
    }

    [Fact]
    public async Task FailedDocumentCannotBeActivated()
    {
        var row = Seed(KnowledgeDocumentStatus.FAILED);

        await Expect.Failure(() => Activate(row), "KNOWLEDGE_DOCUMENT_NOT_READY", 409);
        Assert.Empty(Client().Activations);
        Assert.Equal(KnowledgeDocumentStatus.FAILED, row.Status);
    }

    [Fact]
    public async Task MissingDocumentThrows()
    {
        await Expect.Failure(() => new KnowledgeSetActiveCommandHandler(Actions(), _w.Store, _w.Actor, Client(), _w.Clock).Handle(new(TestData.TenantId, Guid.NewGuid(), 1, true), default), "KNOWLEDGE_DOCUMENT_NOT_FOUND");
    }
}
