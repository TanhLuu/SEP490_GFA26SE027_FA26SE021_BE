using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Commands.AllowanceRegisterExistingConcurrent;

/// <summary>
/// Existing concurrent resources can be registered as allowance usage once per source reference. Caller and benefit validation must pass.
/// </summary>
[Trait("Scope", "Core")]
public sealed class AllowanceRegisterExistingConcurrentCommandHandlerTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private Task<int> Register(string[] references, string service = "b2b-networking-service") =>
        new AllowanceRegisterExistingConcurrentCommandHandler(_w.Actions(), _w.Store, _w.Clock).Handle(new(new(TestData.TenantId, TestData.CompanyId, PackageAllowances.OpenNeeds, service, references)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ImportsExistingResourceOnlyOnce()
    {
        _w.Seed();

        Assert.Equal(1, await Register(["resource-1", "resource-1"]));
        Assert.Equal(0, await Register(["resource-1"]));
        Assert.Equal(1, Assert.Single(_w.Store.Rows<MembershipAllowanceUsage>()).Quantity);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ForbiddenCallerThrows()
    {
        _w.Seed();
        await Expect.Failure(() => Register(["res-1"], "wrong-service"), "BENEFIT_CALLER_FORBIDDEN");
    }
}
