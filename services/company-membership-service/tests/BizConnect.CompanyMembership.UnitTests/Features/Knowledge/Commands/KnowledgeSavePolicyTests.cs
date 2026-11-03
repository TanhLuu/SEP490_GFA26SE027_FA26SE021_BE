using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands;

// FN-031-04 Configure the association assistant messages
public sealed class KnowledgeSavePolicyTests
{
    private readonly KnowledgeWorld _w = new();
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private void Policy() => _w.Store.Seed(new AssociationAiPolicy { ScopeKey="PLATFORM",Disclaimer="AI assistance",NoEvidenceMessage="No supporting evidence",UpdatedAt=TestData.Now,Version=1 });

    private Task<AiPolicyView> Save(long? version = null) =>
        new KnowledgeSavePolicyCommandHandler(Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, new() { Disclaimer = "Association AI disclaimer", Version = version }), default);

    [Fact, UnitCase("FN-031-04", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_04_UTCID03_CreatesTenantOverrideWithPlatformFallbackMessage()
    {
        Policy();

        var result = await Save();

        Assert.Equal(("Association AI disclaimer", "No supporting evidence", false), (result.Disclaimer, result.NoEvidenceMessage, result.Inherited));
        Assert.Single(_w.Store.Rows<AssociationAiPolicy>(), p => p.TenantId == TestData.TenantId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-04", "UTCID04", "A", Pre = "Valid stored state", Input = "Version 1; stored policy version 2",
        Return = "Messages retained", Exception = "BusinessException:409")]
    public async Task FN031_04_UTCID04_StalePolicyCannotOverwriteTenantMessages()
    {
        Policy();
        _w.Store.Seed(new AssociationAiPolicy { ScopeKey = TestData.TenantId.ToString("D"), TenantId = TestData.TenantId, Disclaimer = "Current message", NoEvidenceMessage = "No evidence", Version = 2 });

        await Expect.Failure(() => Save(1), "CONCURRENCY_CONFLICT");
        Assert.Equal("Current message", _w.Store.Rows<AssociationAiPolicy>().Single(p => p.TenantId != null).Disclaimer);
        Assert.Equal(0, _w.Store.Saves);
    }
}
