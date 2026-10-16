using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Identity;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;
public sealed class TargetTenantValidationTests
{
    [Theory]
    [InlineData(null, TargetTenantState.ACTIVE)]
    [InlineData("PLATFORM_OPERATIONAL_ACCESS_DENIED", TargetTenantState.NOT_ACTIVE)]
    public async Task Live_source_controls_operational_status(string? code, TargetTenantState expected)
    {
        var source = new Source(code);
        Assert.Equal(expected, await new PlatformTargetTenantValidation(source).ValidateAsync(Guid.NewGuid(), default));
    }
    [Fact] public async Task Dependency_failure_is_not_treated_as_inactive_or_allowed()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => new PlatformTargetTenantValidation(new Source("PLATFORM_QUOTA_UNAVAILABLE"))
            .ValidateAsync(Guid.NewGuid(), default));
        Assert.Equal(503, error.Status);
    }
    private sealed class Source(string? error) : IPlatformMembershipQuota
    {
        public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => error is null
            ? Task.FromResult<decimal?>(100) : throw new BusinessException(error == "PLATFORM_OPERATIONAL_ACCESS_DENIED" ? 403 : 503, error);
    }
}
