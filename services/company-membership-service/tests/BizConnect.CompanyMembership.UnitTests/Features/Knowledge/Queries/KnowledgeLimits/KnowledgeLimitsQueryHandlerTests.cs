using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries.KnowledgeLimits;

public sealed class KnowledgeLimitsQueryHandlerTests
{
    private readonly TestActor _actor = new();
    private static readonly AssociationKnowledgeOptions Options = new(1024, 5, [".txt"], 256, TimeSpan.FromMinutes(3), 10);

    private Task<object> Handle(Guid tenant) =>
        new KnowledgeLimitsQueryHandler(_actor, Options).Handle(new(tenant), default);

    [Fact]
    public async Task ReturnsKnowledgeLimitsForAssociation()
    {
        var result = await Handle(TestData.TenantId);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task UnauthorizedThrows()
    {
        _actor.Tenant = Guid.NewGuid();

        await Expect.Failure(() => Handle(TestData.TenantId), "ASSOCIATION_ADMIN_REQUIRED", 403);
    }
}
