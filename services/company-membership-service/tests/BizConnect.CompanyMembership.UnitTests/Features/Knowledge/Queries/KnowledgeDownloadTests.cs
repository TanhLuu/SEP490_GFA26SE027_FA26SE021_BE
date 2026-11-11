using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
using BizConnect.CompanyMembership.Application.Features.Knowledge;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries;

// FN-031-02 View, download and check the document quota
public sealed class KnowledgeDownloadTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    private Task<KnowledgeFileDownload> Read(KnowledgeDownloadQuery request, CancellationToken ct = default) =>
        new KnowledgeDownloadQueryHandler(_store, _actor).Handle(request, ct);

    [Fact, UnitCase("FN-031-02", "UTCID02", "A", Pre = "Document belongs to another association", Input = "Download it",
        Return = "No file disclosed", Exception = "BusinessException 404 KNOWLEDGE_DOCUMENT_NOT_FOUND")]
    public async Task FN031_02_UTCID02_OtherTenantDocumentCannotBeDownloaded()
    {
        var row = Seed();
        row.TenantId = Guid.NewGuid();

        await Expect.Failure(() => Read(new(TestData.TenantId, row.DocumentId)), "KNOWLEDGE_DOCUMENT_NOT_FOUND", status: 404);
    }
}
