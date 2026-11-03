using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries;

// FN-031-02 View, download and check document limits
public sealed class KnowledgeLimitsTests
{
    private readonly TestActor _actor=new();
    private static readonly AssociationKnowledgeOptions Options=new(1024,3,[".txt"],256,TimeSpan.FromMinutes(3),10);

    [Fact, UnitCase("FN-031-02", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_02_UTCID06_ReturnsEffectiveLimitsThroughRealQueryHandler()
    {
        var result = await new KnowledgeLimitsQueryHandler(_actor, Options).Handle(new(TestData.TenantId), default);
        var json = JsonSerializer.SerializeToElement(result);

        Assert.Equal(1024, json.GetProperty("MaxFileBytes").GetInt64());
        Assert.Equal(3, json.GetProperty("MaxDocumentsPerTenant").GetInt32());
        Assert.Equal(10, json.GetProperty("MaxPages").GetInt32());
        Assert.Contains("ASSOCIATION_ADMIN_REQUIRED", _actor.Checks);
    }
}
