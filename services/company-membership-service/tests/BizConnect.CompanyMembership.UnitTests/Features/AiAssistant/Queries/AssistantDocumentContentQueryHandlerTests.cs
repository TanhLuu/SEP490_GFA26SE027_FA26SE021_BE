using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Queries;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant.Queries;

public sealed class AssistantDocumentContentQueryHandlerTests
{
    private readonly FakeCompanyStore store = new();
    private readonly AssociationKnowledgeDocument document = new() { DocumentId = Guid.NewGuid(), TenantId = TestData.TenantId,
        Title = "Policy", OriginalFileName = "policy.txt", OriginalFileContent = [65], Status = KnowledgeDocumentStatus.ACTIVE,
        Version = 1, SourceVersion = 2 };
    private readonly FakeKnowledge files;
    public AssistantDocumentContentQueryHandlerTests()
    {
        TestData.ApprovedBusiness(store); TestData.Member(store); store.Seed(document);
        files = new(store);
    }
    private Task<AssistantDocumentContent> Read(Guid? tenant = null) =>
        new AssistantDocumentContentQueryHandler(new TestActor(), store, files, new TestClock())
            .Handle(new(TestData.CompanyId, tenant ?? TestData.TenantId, document.DocumentId), default);

    [Fact]
    public async Task ActiveMemberGetsTextOnlyWithoutChangingTheDocument()
    {
        var result = await Read();
        Assert.Equal("Read-only document content.", result.Text); Assert.Equal(2, result.SourceVersion);
        Assert.Equal(1, files.PreviewCalls); Assert.Equal(1, document.Version); Assert.Equal(new byte[] { 65 }, document.OriginalFileContent);
    }
}
