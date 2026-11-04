using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListAiTenants;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipMaintenance.Queries;

// FN-028-05 Apply verified billing and maintain membership terms
public sealed class ListAiTenantsTests
{
    private readonly FakeCompanyStore _store=new();

    [Fact, UnitCase("FN-028-05", "UTCID09", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN028_05_UTCID09_ReturnsMaintenanceCandidates()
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
