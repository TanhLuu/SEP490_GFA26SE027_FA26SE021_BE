using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Queries;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant.Queries;

public sealed class AssistantDocumentsQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();

    private Task<IReadOnlyList<AssistantDocumentView>> List() =>
        new AssistantDocumentsQueryHandler(_actor, _store, new FakeKnowledge(_store), new TestClock()).Handle(new(TestData.CompanyId, TestData.TenantId), default);

    private void Document(string title, KnowledgeDocumentStatus status, Guid? tenant = null) =>
        _store.Seed(new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant ?? TestData.TenantId, Title = title, Status = status, SourceVersion = 1 });

    [Fact]
    public async Task MemberSeesActiveDocumentsOfTheAssociationByTitle()
    {
        TestData.ApprovedBusiness(_store); TestData.Member(_store);
        Document("Quy chế hội viên", KnowledgeDocumentStatus.ACTIVE);
        Document("Điều lệ", KnowledgeDocumentStatus.ACTIVE);
        Document("Bản nháp", KnowledgeDocumentStatus.FAILED);
        Document("Hiệp hội khác", KnowledgeDocumentStatus.ACTIVE, Guid.NewGuid());

        var documents = await List();

        Assert.Equal(["Điều lệ", "Quy chế hội viên"], documents.Select(d => d.Title));
    }

    [Fact]
    public async Task CompanyWithoutActiveMembershipIsRefused()
    {
        TestData.ApprovedBusiness(_store);

        await Expect.Failure(() => List(), "ACTIVE_MEMBERSHIP_REQUIRED");
    }
}
