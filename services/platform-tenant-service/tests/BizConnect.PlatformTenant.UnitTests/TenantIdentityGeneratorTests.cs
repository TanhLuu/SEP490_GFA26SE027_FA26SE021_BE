using BizConnect.PlatformTenant.Domain.Services;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class TenantIdentityGeneratorTests
{
    [Theory]
    [InlineData("Association", "Legal name")]
    [InlineData(null, "Hội doanh nghiệp")]
    [InlineData("---", "Fallback")]
    public void DefaultGenerator_PreservesExistingCodeAlgorithm(string? preferredName, string legalName)
    {
        var (tenantId, code) = new TenantIdentityGenerator().Generate(preferredName, legalName);
        Assert.NotEqual(Guid.Empty, tenantId);
        Assert.Equal(TenantCodeGenerator.Generate(preferredName, legalName, tenantId), code);
        Assert.EndsWith(tenantId.ToString("N")[..8].ToUpperInvariant(), code);
        Assert.InRange(code.Length, 1, 50);
    }
}
