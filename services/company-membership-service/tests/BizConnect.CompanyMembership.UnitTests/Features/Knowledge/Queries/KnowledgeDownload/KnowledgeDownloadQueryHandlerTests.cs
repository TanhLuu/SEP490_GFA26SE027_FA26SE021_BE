using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
using BizConnect.CompanyMembership.Application.Features.Knowledge;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries.KnowledgeDownload;

public sealed class KnowledgeDownloadQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    private Task<KnowledgeFileDownload> Read(KnowledgeDownloadQuery request, CancellationToken ct = default) =>
        new KnowledgeDownloadQueryHandler(_store, _actor).Handle(request, ct);

    [Fact]
    public async Task OtherTenantDocumentCannotBeDownloaded()
    {
        var row = Seed();
        row.TenantId = Guid.NewGuid();

        await Expect.Failure(() => Read(new(TestData.TenantId, row.DocumentId)), "KNOWLEDGE_DOCUMENT_NOT_FOUND", status: 404);
    }
}
