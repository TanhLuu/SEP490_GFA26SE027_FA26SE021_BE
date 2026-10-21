using System.Security.Claims;
using BizConnect.PlatformTenant.API.Controllers;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Controller boundary only: no application host, database or external service.
public sealed class InsightsAiCapabilityBoundaryTests
{
    private sealed class Reader(bool enabled) : IPackageCapabilityReader
    {
        public int Calls;
        public Task<PackageCapability> ReadAsync(Guid tenant, string code, CancellationToken ct)
        {
            Calls++;
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new PackageCapability(tenant, code, enabled, now, now.AddSeconds(10)));
        }
    }

    private static InternalPackageCapabilitiesController Controller(Reader reader, string service, Guid tenant) => new(reader)
    {
        ControllerContext = new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim("sub", service), new Claim("insights.read.tenant", tenant.ToString("D"))], "test"))
            }
        }
    };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InsightsMayReadAiAccessWithoutOverridingThePackageDecision(bool enabled)
    {
        var tenant = Guid.NewGuid(); var reader = new Reader(enabled);
        var result = await Controller(reader, "insights-audit-service", tenant).Get(tenant, "AI_ACCESS", default);
        var capability = Assert.IsType<PackageCapability>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(tenant, capability.TenantId); Assert.Equal("AI_ACCESS", capability.Code);
        Assert.Equal(enabled, capability.IsEnabled); Assert.Equal(1, reader.Calls);
    }

    [Theory]
    [InlineData("insights-audit-service", "AI_ACCESS", true)]
    [InlineData("insights-audit-service", "UNSUPPORTED_CAPABILITY", false)]
    [InlineData("b2b-networking-service", "AI_ACCESS", false)]
    [InlineData("unknown-service", "AI_ACCESS", false)]
    [InlineData("community-event-service", "AI_ACCESS", false)]
    public async Task ForeignTenantAndUnrelatedServiceCodesNeverReachTheReader(string service, string code, bool foreignTenant)
    {
        var tenant = Guid.NewGuid(); var reader = new Reader(true);
        var result = await Controller(reader, service, tenant).Get(foreignTenant ? Guid.NewGuid() : tenant, code, default);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(result.Result).StatusCode);
        Assert.Equal(0, reader.Calls);
    }
}
