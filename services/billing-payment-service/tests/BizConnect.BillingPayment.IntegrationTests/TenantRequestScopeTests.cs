using BizConnect.Tenancy;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

public sealed class TenantRequestScopeTests
{
    [Theory]
    [InlineData("/api/billing/charge-rules")]
    [InlineData("/api/billing/tenant-payment-configurations/11111111-1111-1111-1111-111111111111")]
    [InlineData("/api/billing/payment-channels/available")]
    [InlineData("/api/billing/invoices")]
    [InlineData("/api/admin/billing/association-revenue")]
    [InlineData("/api/internal/billing/membership-fee-policy/resolve")]
    public void Association_query_narrows_database_scope(string path)
    {
        var tenant = Guid.NewGuid();
        var request = Request(path, tenant);
        var scope = TenantDataHttp.Resolve(request, Program.TenantQueryScopes);
        Assert.False(scope.System);
        Assert.Equal(tenant, scope.TenantId);
    }

    [Theory]
    [InlineData("/api/billing/payos/webhook")]
    [InlineData("/api/billing/platform-payment-channel")]
    [InlineData("/api/billing/payment-intents/11111111-1111-1111-1111-111111111111")]
    [InlineData("/api/admin/billing/payment-channels")]
    [InlineData("/api/billing/invoices-extra")]
    public void Global_and_callback_routes_ignore_untrusted_query_scope(string path)
    {
        var scope = TenantDataHttp.Resolve(Request(path, Guid.NewGuid()), Program.TenantQueryScopes);
        Assert.True(scope.System);
        Assert.Null(scope.TenantId);
    }

    [Fact]
    public void Sa_global_report_stays_global_and_route_tenant_takes_precedence()
    {
        var request = Request("/api/admin/billing/association-revenue", null);
        Assert.True(TenantDataHttp.Resolve(request, Program.TenantQueryScopes).System);
        var routeTenant = Guid.NewGuid();
        request = Request("/api/internal/tenants/selected", Guid.NewGuid());
        request.Request.RouteValues["tenantId"] = routeTenant.ToString();
        Assert.Equal(routeTenant, TenantDataHttp.Resolve(request, Program.TenantQueryScopes).TenantId);
    }

    private static DefaultHttpContext Request(string path, Guid? tenant)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        if (tenant is { } id) context.Request.QueryString = new QueryString("?tenantId=" + id);
        return context;
    }
}
