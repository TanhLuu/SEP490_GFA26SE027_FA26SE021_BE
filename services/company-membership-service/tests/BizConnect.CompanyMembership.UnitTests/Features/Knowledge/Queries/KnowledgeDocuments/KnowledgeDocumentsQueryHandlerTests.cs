using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries.KnowledgeDocuments;

public sealed class KnowledgeDocumentsQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private FakeKnowledge Client() => _client ??=new(_store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    [Fact]
    public async Task OtherAssociationCannotListDocuments()
    {
        Seed();
        _actor.Tenant = Guid.NewGuid();

        await Expect.Failure(() => new KnowledgeDocumentsQueryHandler(_actor, Client()).Handle(new(TestData.TenantId), default), "ASSOCIATION_ADMIN_REQUIRED", 403);
    }
}
