using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
using BizConnect.CompanyMembership.Application.Features.Knowledge;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries;

// FN-031-02 View, download and check document limits
public sealed class KnowledgeDownloadTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private static byte[] Content => Encoding.UTF8.GetBytes("Business member guide");
    private AssociationKnowledgeDocument Seed(KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE) => _store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Member guide",OriginalFileName="guide.txt",OriginalFileContent=Content,DetectedFileType="txt",CharacterCount=Content.Length,PageCount=1,SourceVersion=1,Status=status,UploadedBy=TestData.AccountId,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=2 });

    private Task<KnowledgeFileDownload> Read(KnowledgeDownloadQuery request, CancellationToken ct = default) =>
        new KnowledgeDownloadQueryHandler(_store, _actor).Handle(request, ct);

    [Fact, UnitCase("FN-031-02", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_02_UTCID04_DownloadsExactOriginalWithSafeContentType()
    {
        var row = Seed();

        var result = await Read(new(TestData.TenantId, row.DocumentId));

        Assert.Equal(Content, result.Content);
        Assert.Equal(("text/plain", "guide.txt"), (result.ContentType, result.FileName));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-031-02", "UTCID05", "A", Pre = "Document belongs to another tenant", Input = "Valid request",
        Return = "No binary disclosed", Exception = "BusinessException:404")]
    public async Task FN031_02_UTCID05_OtherTenantDocumentCannotBeDownloaded()
    {
        var row = Seed();
        row.TenantId = Guid.NewGuid();

        await Expect.Failure(() => Read(new(TestData.TenantId, row.DocumentId)), "KNOWLEDGE_DOCUMENT_NOT_FOUND", status: 404);
    }
}
