using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class QuotaDefinitionTests
{
    [Fact]
    public void Create_WithValidValues_CreatesQuota()
    {
        var quota = QuotaDefinition.Create("MEMBER", "Members", "ACCOUNT", null);

        Assert.NotEqual(Guid.Empty, quota.QuotaId);
        Assert.Equal("ACCOUNT", quota.Unit);
    }

    [Theory]
    [InlineData(null, "Quota", "UNIT")]
    [InlineData("", "Quota", "UNIT")]
    [InlineData("QUOTA", null, "UNIT")]
    [InlineData("QUOTA", "Quota", null)]
    [InlineData("QUOTA", "Quota", "  ")]
    public void Create_WithEmptyRequiredValue_Throws(
        string? code,
        string? name,
        string? unit)
    {
        Assert.Throws<DomainValidationException>(() => QuotaDefinition.Create(
            code,
            name,
            unit,
            null));
    }
}
