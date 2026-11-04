using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries;

// FN-031-02 View, download and check document limits
public sealed class KnowledgeDocumentsTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private FakeKnowledge Client() => _client ??=new(_store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    [Fact, UnitCase("FN-031-02", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_02_UTCID03_ReturnsTenantDocumentMetadataAndBinaryAvailability()
    {
        var row = Seed();

        var result = await new KnowledgeDocumentsQueryHandler(_actor, Client()).Handle(new(TestData.TenantId), default);

        Assert.Equal(row.DocumentId, Assert.Single(result).DocumentId);
        Assert.True(result[0].HasOriginalFile);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-031-02", "UTCID07", "A", Pre = "Caller administers another association", Input = "List this association's documents",
        Return = "No metadata disclosed", Exception = "BusinessException:403 ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN031_02_UTCID07_OtherAssociationCannotListDocuments()
    {
        Seed();
        _actor.Tenant = Guid.NewGuid();

        await Expect.Failure(() => new KnowledgeDocumentsQueryHandler(_actor, Client()).Handle(new(TestData.TenantId), default), "ASSOCIATION_ADMIN_REQUIRED", 403);
    }
}
