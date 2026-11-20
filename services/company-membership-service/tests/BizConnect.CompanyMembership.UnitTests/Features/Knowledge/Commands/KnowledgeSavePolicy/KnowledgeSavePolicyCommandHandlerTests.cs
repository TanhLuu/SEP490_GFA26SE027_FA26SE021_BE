using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands.KnowledgeSavePolicy;

public sealed class KnowledgeSavePolicyCommandHandlerTests
{
    private readonly KnowledgeWorld _w = new();
    private FakeKnowledge Client() => _client ??=new(_w.Store);
    private FakeKnowledge? _client;
    private AssociationKnowledgeActions Actions() => new(_w.Store,_w.Actor,Client(),KnowledgeWorld.Options,_w.Clock,_w.Store,Client());
    private void Policy() => _w.Store.Seed(new AssociationAiPolicy { ScopeKey="PLATFORM",Disclaimer="AI assistance",NoEvidenceMessage="No supporting evidence",UpdatedAt=TestData.Now,Version=1 });

    private Task<AiPolicyView> Save(long? version = null) =>
        new KnowledgeSavePolicyCommandHandler(Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, new() { Disclaimer = "Association AI disclaimer", Version = version }), default);

    [Fact]
    public async Task CreatesTenantOverrideWithPlatformFallbackMessage()
    {
        Policy();

        var result = await Save();

        Assert.Equal(("Association AI disclaimer", "No supporting evidence", false), (result.Disclaimer, result.NoEvidenceMessage, result.Inherited));
        Assert.Single(_w.Store.Rows<AssociationAiPolicy>(), p => p.TenantId == TestData.TenantId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task PlatformPolicyMustExist()
    {
        await Expect.Failure(() => Save(), "AI_POLICY_NOT_CONFIGURED");
        Assert.Equal(0, _w.Store.Saves);
    }
}
