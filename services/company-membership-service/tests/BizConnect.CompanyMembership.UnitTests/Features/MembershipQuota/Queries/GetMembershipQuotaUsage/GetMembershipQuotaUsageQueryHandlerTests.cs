using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.GetMembershipQuotaUsage;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipQuota.Queries.GetMembershipQuotaUsage;

public sealed class GetMembershipQuotaUsageQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly FakePlatformQuota _quota = new();

    private Task<MembershipQuotaUsage> Handle(Guid tenantId) =>
        new GetMembershipQuotaUsageQueryHandler(_store, _store, _actor, _quota).Handle(new(tenantId), default);

    [Fact]
    public async Task ReturnsQuotaUsageForTenant()
    {
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = TestData.CompanyId, Status = MembershipStatus.ACTIVE, CreatedAt = TestData.Now, Version = 1 });

        var result = await Handle(TestData.TenantId);

        Assert.Equal(TestData.TenantId, result.TenantId);
        Assert.Equal(1, result.Active);
        Assert.Equal(0, result.Reserved);
        Assert.Equal(1, result.UsageValue);
        Assert.Equal(100, result.LimitValue);
    }

    [Fact]
    public async Task UnauthorizedThrows()
    {
        _actor.Tenant = Guid.NewGuid();

        await Expect.Failure(() => Handle(TestData.TenantId), "ASSOCIATION_ADMIN_REQUIRED", 403);
    }
}
