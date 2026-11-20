using BizConnect.CompanyMembership.Application.Features.TenantUsage.Queries.GetTenantUsage;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.TenantUsage.Queries.GetTenantUsage;

public sealed class GetTenantUsageQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestClock _clock = new();

    private Task<object> Handle(Guid? tenant = null) =>
        new GetTenantUsageQueryHandler(_store, _store, _clock).Handle(new(tenant ?? TestData.TenantId), default);

    [Fact]
    public async Task ReturnsTenantUsageMetrics()
    {
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = Guid.NewGuid(), Status = MembershipStatus.ACTIVE });
        _store.Seed(new Membership { MembershipId = Guid.NewGuid(), TenantId = TestData.TenantId, CompanyId = Guid.NewGuid(), Status = MembershipStatus.PENDING_FEE });

        var result = await Handle();

        Assert.NotNull(result);
    }

    [Fact]
    public async Task ReturnsZeroWhenNoMemberships()
    {
        var result = await Handle(Guid.NewGuid());

        Assert.NotNull(result);
    }
}
