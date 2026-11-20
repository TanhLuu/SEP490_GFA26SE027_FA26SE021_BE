using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListAiTenants;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipMaintenance.Queries.ListAiTenants;

public sealed class ListAiTenantsQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();

    [Fact]
    public async Task ReturnsMaintenanceCandidates()
    {
        var id = TestData.TenantId;
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), CompanyId = TestData.CompanyId, TenantId = id, Status = MembershipStatus.ACTIVE });
        var source = new FakeMaintenance(_store);

        var result = await new ListAiTenantsQueryHandler(source).Handle(new(null), default);

        Assert.Equal(id, Assert.Single(result));
        Assert.Single(source.Calls);
        Assert.Equal(0, _store.Saves);
    }
}
