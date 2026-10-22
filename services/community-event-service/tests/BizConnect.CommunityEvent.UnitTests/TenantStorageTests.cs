using System.Security.Claims;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class TenantStorageTests
{
    private sealed class Lookup(params Guid[] ready) : ITenantSchemaLookup
    {
        public string? ReadySchema(Guid tenantId) => ready.Contains(tenantId) ? TenantSchemaNames.For(tenantId) : null;
        public ValueTask<string?> ReadySchemaAsync(Guid tenantId, CancellationToken ct) => ValueTask.FromResult(ReadySchema(tenantId));
        public Task<IReadOnlyList<Guid>> ReadyTenantsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>(ready);
    }

    [Fact]
    public void Schema_name_derives_only_from_the_tenant_id()
    {
        var tenant = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");
        Assert.Equal("t_0f8fad5bd9cb469fa16570867728950e", TenantSchemaNames.For(tenant));
        Assert.Equal("\"t_0f8fad5bd9cb469fa16570867728950e\"", TenantSchemaNames.Quote(TenantSchemaNames.For(tenant)));
        Assert.Throws<ArgumentException>(() => TenantSchemaNames.For(Guid.Empty));
        foreach (var unsafeName in new[] { "public", "t_x\"; DROP SCHEMA public; --", "T_0F8FAD5BD9CB469FA16570867728950E", "t_0f8fad5b" })
            Assert.Throws<ArgumentException>(() => TenantSchemaNames.Quote(unsafeName));
    }

    [Theory]
    [InlineData(null, TenantStorageMode.Shared)]
    [InlineData("Shared", TenantStorageMode.Shared)]
    [InlineData("Isolated", TenantStorageMode.Isolated)]
    public void Storage_mode_defaults_to_the_shared_layout(string? value, TenantStorageMode expected) =>
        Assert.Equal(expected, TenantSchemaNames.Mode(Config(("TenantSchemas:Mode", value))));

    [Fact]
    public void Unknown_storage_mode_is_rejected_instead_of_guessed() =>
        Assert.Throws<InvalidOperationException>(() => TenantSchemaNames.Mode(Config(("TenantSchemas:Mode", "isolated"))));

    [Fact]
    public async Task Data_scope_flows_into_awaited_work_and_is_restored()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Assert.True(TenantData.Current.System);
        using (TenantData.ForTenant(a))
        {
            Assert.Equal(a, await Task.Run(async () => { await Task.Yield(); return TenantData.Current.TenantId; }));
            using (TenantData.ForTenant(b)) Assert.Equal(b, TenantData.Current.TenantId);
            Assert.Equal(a, TenantData.Current.TenantId);
        }
        Assert.True(TenantData.Current.System);
        Assert.Null(TenantData.Current.TenantId);
    }

    [Fact]
    public async Task Concurrent_flows_never_see_each_others_scope()
    {
        var tenants = Enumerable.Range(0, 32).Select(_ => Guid.NewGuid()).ToArray();
        var seen = await Task.WhenAll(tenants.Select(async tenant =>
        {
            using var scope = TenantData.ForTenant(tenant);
            await Task.Delay(5);
            return TenantData.Current.TenantId;
        }));
        Assert.Equal(tenants, seen.Select(x => x!.Value));
    }

    [Fact]
    public void Association_routes_and_private_reads_select_their_association()
    {
        var tenant = Guid.NewGuid();
        Assert.Equal(tenant, TenantDataHttp.Resolve(Request("/api/tenants/x/articles", route: tenant.ToString())).TenantId);
        Assert.Equal(tenant, TenantDataHttp.Resolve(Request("/api/internal/insights/snapshot", query: tenant.ToString())).TenantId);
        // A tenantId query on a public route never selects storage; neither do empty or malformed values.
        Assert.True(TenantDataHttp.Resolve(Request("/api/public/x", query: tenant.ToString())).System);
        Assert.True(TenantDataHttp.Resolve(Request("/api/tenants/x", route: Guid.Empty.ToString())).System);
        Assert.True(TenantDataHttp.Resolve(Request("/api/tenants/x", route: "PLATFORM")).System);
        Assert.True(TenantDataHttp.Resolve(Request("/health/ready")).System);
    }

    [Fact]
    public void Shared_storage_keeps_the_server_search_path()
    {
        var path = new SchemaTenantSearchPath(TenantStorageMode.Shared, new Lookup(), "public");
        Assert.Null(path.Resolve(TenantDataScope.ForTenant(Guid.NewGuid())));
        Assert.Null(path.Resolve(TenantDataScope.SystemWide));
    }

    [Fact]
    public async Task Isolated_storage_uses_only_the_associations_ready_schema()
    {
        var ready = Guid.NewGuid();
        var provisioning = Guid.NewGuid();
        var path = new SchemaTenantSearchPath(TenantStorageMode.Isolated, new Lookup(ready), "public");
        Assert.Equal($"\"{TenantSchemaNames.For(ready)}\"", path.Resolve(TenantDataScope.ForTenant(ready)));
        Assert.Equal($"\"{TenantSchemaNames.For(ready)}\"", await path.ResolveAsync(TenantDataScope.ForTenant(ready), default));
        Assert.Equal("public", path.Resolve(TenantDataScope.SystemWide));
        // Never falls back to shared rows or another association's schema.
        Assert.Equal(provisioning, Assert.Throws<TenantStorageUnavailableException>(() => path.Resolve(TenantDataScope.ForTenant(provisioning))).TenantId);
        await Assert.ThrowsAsync<TenantStorageUnavailableException>(async () => await path.ResolveAsync(TenantDataScope.ForTenant(provisioning), default));
    }

    [Fact]
    public async Task Background_work_runs_once_per_ready_association_and_isolates_failures()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var shared = await new TenantWorkScopes(new(TenantStorageMode.Shared), new Lookup(a, b)).ScopesAsync(default);
        Assert.Equal([TenantDataScope.SystemWide], shared);

        var visited = new List<Guid?>();
        var failures = 0;
        await new TenantWorkScopes(new(TenantStorageMode.Isolated), new Lookup(a, b)).ForEachAsync(_ =>
        {
            visited.Add(TenantData.Current.TenantId);
            return TenantData.Current.TenantId == a ? throw new InvalidOperationException() : Task.CompletedTask;
        }, () => failures++, default);
        Assert.Equal([a, b], visited);
        Assert.Equal(1, failures);
        Assert.True(TenantData.Current.System);
    }

    [Fact]
    public async Task Storage_endpoint_answers_only_for_the_signed_association()
    {
        var tenant = Guid.NewGuid();
        var registry = new TenantSchemaRegistry(NpgsqlDataSource.Create("Host=127.0.0.1;Port=1"), TimeProvider.System, "public.community_tenant_schemas");
        var provisioner = new TenantSchemaProvisioner("Host=127.0.0.1;Port=1", registry,
            (connection, schema) => new CommunityEventDbContext(TenantSchemaProvisioner.Options<CommunityEventDbContext>(connection, schema)), "test");
        var caller = new ClaimsPrincipal(new ClaimsIdentity([new Claim("platform.tenant", tenant.ToString("D"))], "PlatformService"));
        Assert.Equal(200, Assert.IsAssignableFrom<IStatusCodeHttpResult>(
            await TenantSchemaHttp.EnsureStorageAsync(tenant, caller, new(TenantStorageMode.Shared), provisioner, default)).StatusCode);
        Assert.IsType<ForbidHttpResult>(await TenantSchemaHttp.EnsureStorageAsync(Guid.NewGuid(), caller, new(TenantStorageMode.Shared), provisioner, default));
    }

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();

    private static HttpContext Request(string path, string? route = null, string? query = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        if (query is not null) context.Request.QueryString = new QueryString("?tenantId=" + query);
        if (route is not null) context.Request.RouteValues["tenantId"] = route;
        return context;
    }
}
