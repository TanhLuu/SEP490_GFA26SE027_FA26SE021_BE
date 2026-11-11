using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListAiTenants;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipMaintenance.Queries;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class ListAiTenantsTests
{
    private readonly FakeCompanyStore _store=new();

    [Fact, UnitCase("FN-028-01", "UTCID15", "N", Pre = "One association with an active member", Input = "List associations for AI maintenance",
        Return = "That association returned", Exception = "None")]
    public async Task FN028_01_UTCID15_ReturnsMaintenanceCandidates()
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
