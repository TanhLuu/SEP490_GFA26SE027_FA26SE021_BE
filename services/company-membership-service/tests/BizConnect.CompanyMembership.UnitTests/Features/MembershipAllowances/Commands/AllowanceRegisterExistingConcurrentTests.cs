using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Commands;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class AllowanceRegisterExistingConcurrentTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private Task<int> Register() =>
        new AllowanceRegisterExistingConcurrentCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(new(TestData.TenantId, TestData.CompanyId, PackageAllowances.OpenNeeds, "b2b-networking-service", ["resource-1", "resource-1"])), default);

    [Fact, UnitCase("FN-028-01", "UTCID06", "N", Pre = "Source repeats same active resource", Input = "Two baseline reconciliations",
        Return = "One slot accounted", Exception = "None")]
    public async Task FN028_01_UTCID06_ImportsExistingResourceOnlyOnce()
    {
        _w.Seed();

        Assert.Equal(1, await Register());
        Assert.Equal(0, await Register());
        Assert.Equal(1, Assert.Single(_w.Store.Rows<MembershipAllowanceUsage>()).Quantity);
    }
}
