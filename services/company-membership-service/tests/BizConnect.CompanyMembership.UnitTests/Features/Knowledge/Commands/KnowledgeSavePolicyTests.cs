using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands;

// FN-031-04 Configure the association's assistant messages
public sealed class KnowledgeSavePolicyTests
{
    private readonly KnowledgeWorld _w = new();
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private void Policy() => _w.Store.Seed(new AssociationAiPolicy { ScopeKey="PLATFORM",Disclaimer="AI assistance",NoEvidenceMessage="No supporting evidence",UpdatedAt=TestData.Now,Version=1 });

    private Task<AiPolicyView> Save(long? version = null) =>
        new KnowledgeSavePolicyCommandHandler(Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, new() { Disclaimer = "Association AI disclaimer", Version = version }), default);

    [Fact, UnitCase("FN-031-04", "UTCID01", "N", Pre = "Platform AI policy configured; no association override", Input = "AA saves its disclaimer",
        Return = "Association override stored; platform no-evidence message kept", Exception = "None")]
    public async Task FN031_04_UTCID01_CreatesTenantOverrideWithPlatformFallbackMessage()
    {
        Policy();

        var result = await Save();

        Assert.Equal(("Association AI disclaimer", "No supporting evidence", false), (result.Disclaimer, result.NoEvidenceMessage, result.Inherited));
        Assert.Single(_w.Store.Rows<AssociationAiPolicy>(), p => p.TenantId == TestData.TenantId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-031-04", "UTCID03", "A", Pre = "Platform AI policy has not been configured", Input = "Save the association disclaimer",
        Return = "Nothing saved", Exception = "BusinessException:503 AI_POLICY_NOT_CONFIGURED")]
    public async Task FN031_04_UTCID03_PlatformPolicyMustExist()
    {
        await Expect.Failure(() => Save(), "AI_POLICY_NOT_CONFIGURED");
        Assert.Equal(0, _w.Store.Saves);
    }
}
