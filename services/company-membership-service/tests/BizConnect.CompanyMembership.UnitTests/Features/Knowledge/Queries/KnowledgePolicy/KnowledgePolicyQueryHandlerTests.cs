using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries.KnowledgePolicy;

public sealed class KnowledgePolicyQueryHandlerTests
{
    private readonly KnowledgeWorld _w = new();
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private void Policy() => _w.Store.Seed(new AssociationAiPolicy { ScopeKey="PLATFORM",Disclaimer="AI assistance",NoEvidenceMessage="No supporting evidence",UpdatedAt=TestData.Now,Version=1 });

    [Fact]
    public async Task InheritsPlatformMessagesWhenNoTenantOverride()
    {
        Policy();

        var result = await new KnowledgePolicyQueryHandler(Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, null), default);

        Assert.True(result.Inherited);
        Assert.Equal("AI assistance", result.Disclaimer);
        Assert.Equal(0, _w.Store.Saves);
    }
}
