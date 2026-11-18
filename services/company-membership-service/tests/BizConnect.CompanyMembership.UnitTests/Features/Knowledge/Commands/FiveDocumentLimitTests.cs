using System.Text;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands;

public sealed class FiveDocumentLimitTests
{
    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public async Task NewUploadsAreBlockedAtFiveButExistingDocumentsAreKept(int count)
    {
        var world=new KnowledgeWorld();var client=new FakeKnowledge(world.Store);
        var options=KnowledgeWorld.Options with {MaxDocumentsPerTenant=5};
        var bytes=Encoding.UTF8.GetBytes("Test document content");
        for(var i=0;i<count;i++)world.Store.Seed(new AssociationKnowledgeDocument {
            DocumentId=Guid.NewGuid(),TenantId=TestData.TenantId,Title="Existing document",Status=KnowledgeDocumentStatus.INACTIVE,
            OriginalFileName="existing.txt",OriginalFileContent=bytes,SourceVersion=1,Version=1 });
        var actions=new AssociationKnowledgeActions(world.Store,world.Actor,client,options,world.Clock,world.Store,client);
        var handler=new KnowledgeUploadCommandHandler(actions,world.Store,world.Actor,client,options,world.Clock,world.Store);
        var failure=await Assert.ThrowsAsync<BusinessException>(()=>handler.Handle(new(TestData.TenantId,null,null,
            "New document","new.txt","text/plain",bytes.Length,new MemoryStream(bytes)),default));
        Assert.Equal("KNOWLEDGE_DOCUMENT_LIMIT_REACHED",failure.Code);
        Assert.Equal(count,world.Store.Rows<AssociationKnowledgeDocument>().Count());
        Assert.Empty(client.Uploads);
    }
}
