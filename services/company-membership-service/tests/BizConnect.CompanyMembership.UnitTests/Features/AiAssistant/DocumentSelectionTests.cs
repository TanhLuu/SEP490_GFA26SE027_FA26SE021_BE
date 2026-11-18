using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Queries;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant;

public sealed class DocumentSelectionTests
{
    private readonly FakeCompanyStore store=new();
    private readonly TestActor actor=new();
    private readonly TestClock clock=new();
    private AssociationKnowledgeDocument Add(Guid? tenant=null,KnowledgeDocumentStatus status=KnowledgeDocumentStatus.ACTIVE)
        => store.Seed(new AssociationKnowledgeDocument { DocumentId=Guid.NewGuid(),TenantId=tenant ?? TestData.TenantId,
            Title="Guide",Status=status,SourceVersion=1,OriginalFileName="private.docx",OriginalFileContent=[1,2,3] });

    [Fact]
    public async Task CatalogReturnsOnlyActiveTenantMetadataForTheOwner()
    {
        TestData.ApprovedBusiness(store);TestData.Member(store);
        var expected=Add();Add(status:KnowledgeDocumentStatus.INACTIVE);Add(Guid.NewGuid());
        var query=new AssistantDocumentsQueryHandler(actor,store,new FakeKnowledge(store),clock);
        var result=await query.Handle(new(TestData.CompanyId,TestData.TenantId),default);
        Assert.Equal(expected.DocumentId,Assert.Single(result).DocumentId);
        var json=System.Text.Json.JsonSerializer.Serialize(result);
        Assert.DoesNotContain("Original",json);Assert.DoesNotContain("Uploaded",json);
        actor.Company=Guid.NewGuid();
        await Assert.ThrowsAsync<BusinessException>(()=>query.Handle(new(TestData.CompanyId,TestData.TenantId),default));
    }

    [Fact]
    public async Task ExpiredMembershipCannotReadCatalog()
    {
        TestData.ApprovedBusiness(store);var member=TestData.Member(store);
        member.EndsAt=TestData.Now.AddMinutes(-1);
        var query=new AssistantDocumentsQueryHandler(actor,store,new FakeKnowledge(store),clock);
        await Assert.ThrowsAsync<BusinessException>(()=>query.Handle(new(TestData.CompanyId,TestData.TenantId),default));
    }

    [Fact]
    public async Task SelectionCannotBroadenAuthorityOrChargeAnInvalidQuestion()
    {
        TestData.ApprovedBusiness(store);TestData.Member(store);
        var valid=Add();var inactive=Add(status:KnowledgeDocumentStatus.INACTIVE);var foreign=Add(Guid.NewGuid());
        var documents=store.Rows<AssociationKnowledgeDocument>().Select(KnowledgeDocumentView.From).ToArray();
        Assert.Equal(new[]{valid.DocumentId},AssistantDocumentSelection.Resolve(TestData.TenantId,null,documents));
        Assert.Equal(new[]{valid.DocumentId},AssistantDocumentSelection.Resolve(TestData.TenantId,[valid.DocumentId],documents));
        foreach(var invalid in new Guid[][] { [],[Guid.Empty],[valid.DocumentId,valid.DocumentId],[inactive.DocumentId],[foreign.DocumentId],[Guid.NewGuid()],Enumerable.Range(0,6).Select(_=>Guid.NewGuid()).ToArray() })
            Assert.Throws<BusinessException>(()=>AssistantDocumentSelection.Resolve(TestData.TenantId,invalid,documents));
        var client=new FakeAssistant();
        var benefits=new MembershipAllowanceActions(store,actor,clock,new FakeTenantValidation(),new FakePlatformQuota());
        var handler=new AiAssistantCommandHandler(actor,store,client,clock,benefits,new FakeKnowledge(store));
        await Assert.ThrowsAsync<BusinessException>(()=>handler.Handle(new(AiAssistantOperation.Answer,
            TestData.TenantId,TestData.CompanyId,Guid.NewGuid(),new("Question",Guid.NewGuid(),[foreign.DocumentId])),default));
        Assert.Empty(client.Calls);Assert.Empty(store.Rows<MembershipAllowanceUsage>());
    }
}
