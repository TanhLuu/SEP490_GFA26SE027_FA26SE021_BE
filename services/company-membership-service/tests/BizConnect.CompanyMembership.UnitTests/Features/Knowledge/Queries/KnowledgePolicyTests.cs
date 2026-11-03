using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries;

// FN-031-04 Configure the association assistant messages
public sealed class KnowledgePolicyTests
{
    private readonly KnowledgeWorld _w = new();
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private void Policy() => _w.Store.Seed(new AssociationAiPolicy { ScopeKey="PLATFORM",Disclaimer="AI assistance",NoEvidenceMessage="No supporting evidence",UpdatedAt=TestData.Now,Version=1 });

    [Fact, UnitCase("FN-031-04", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_04_UTCID05_InheritsPlatformMessagesWhenNoTenantOverride()
    {
        Policy();

        var result = await new KnowledgePolicyQueryHandler(Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, null), default);

        Assert.True(result.Inherited);
        Assert.Equal("AI assistance", result.Disclaimer);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-04", "UTCID06", "A", Pre = "Company has no active tenant membership", Input = "Valid request",
        Return = "No tenant policy disclosed", Exception = "BusinessException:403")]
    public async Task FN031_04_UTCID06_OwnerWithoutActiveMembershipCannotReadTenantPolicy()
    {
        Policy();

        await Expect.Failure(() => new KnowledgePolicyQueryHandler(Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, TestData.CompanyId), default), "MEMBERSHIP_NOT_ACTIVE", status: 403);
    }
}
