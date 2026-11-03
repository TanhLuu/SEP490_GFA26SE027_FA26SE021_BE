using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Commands;

// FN-031-04 Configure the association assistant messages
public sealed class KnowledgeResetPolicyTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private void Policy() => _store.Seed(new AssociationAiPolicy { ScopeKey="PLATFORM",Disclaimer="AI assistance",NoEvidenceMessage="No supporting evidence",UpdatedAt=TestData.Now,Version=1 });

    private Task<bool> Execute(KnowledgeResetPolicyCommand request, CancellationToken ct = default) =>
        new KnowledgeResetPolicyCommandHandler(_store, _actor).Handle(request, ct);

    [Fact, UnitCase("FN-031-04", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_04_UTCID01_RemovesOnlyAssociationOverride()
    {
        Policy();
        _store.Seed(new AssociationAiPolicy { ScopeKey = TestData.TenantId.ToString("D"), TenantId = TestData.TenantId, Disclaimer = "Own", NoEvidenceMessage = "Own fallback", Version = 2 });

        Assert.True(await Execute(new(TestData.TenantId, 2)));
        Assert.Equal("PLATFORM", Assert.Single(_store.Rows<AssociationAiPolicy>()).ScopeKey);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-031-04", "UTCID02", "A", Pre = "Valid stored state", Input = "Stale reset version",
        Return = "Override retained", Exception = "BusinessException:409")]
    public async Task FN031_04_UTCID02_StaleResetCannotDeleteOverride()
    {
        _store.Seed(new AssociationAiPolicy { ScopeKey = TestData.TenantId.ToString("D"), TenantId = TestData.TenantId, Version = 2 });

        await Expect.Failure(() => Execute(new(TestData.TenantId, 1)), "CONCURRENCY_CONFLICT");
        Assert.Single(_store.Rows<AssociationAiPolicy>());
        Assert.Empty(_store.Removed);
    }
}
