using System.Net;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.API.Extensions;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class AuditIpTests
{
    private sealed class Actor(Guid id, string? ip) : ICurrentAccount
    {
        public bool IsAuthenticated => true;
        public Guid? AccountId => id;
        public Guid? TenantId => null;
        public string? IpAddress => ip;
        public bool IsSuperAdmin => true;
        public IReadOnlyCollection<string> Roles => ["SUPER_ADMIN"];
        public IReadOnlyCollection<string> Permissions => [];
        public bool HasPermission(string permission) => false;
    }

    [Theory]
    [InlineData(true, "::ffff:203.0.113.5", "203.0.113.5")]
    [InlineData(true, "2001:db8::42", "2001:db8::42")]
    [InlineData(false, "203.0.113.5", null)]
    [InlineData(true, null, null)]
    public async Task HistoryPersistsOnlyOriginatingActorsIpAndExposesItInEvidence(bool matchingActor, string? ip, string? expected)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var actorId = Guid.NewGuid();
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>()
            .UseSqlite(connection).Options, new Actor(actorId, ip));
        await db.Database.EnsureCreatedAsync();
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "AUDIT-IP", "Audit IP", matchingActor ? actorId : Guid.NewGuid(), DateTimeOffset.UtcNow);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var history = await db.TenantStatusHistory.SingleAsync();
        Assert.Equal(expected, history.IpAddress);
        var page = await new InsightsReader(db).EvidenceAsync(null, "tenant-history", null, 100, default);
        Assert.Equal(expected, Assert.Single(page.Items).IpAddress);
        // Later reads/refetches cannot overwrite the persisted origin with the reader's IP.
        db.SaveChanges();
        Assert.Equal(expected, (await db.TenantStatusHistory.AsNoTracking().SingleAsync()).IpAddress);
    }

    [Theory]
    [InlineData("127.0.0.1", "203.0.113.9")]
    [InlineData("192.0.2.20", "192.0.2.20")]
    public async Task ForwardingAcceptsOnlyKnownProxy(string peer, string expected)
    {
        using var services = new ServiceCollection().AddAuditForwarding(new ConfigurationBuilder().Build()).BuildServiceProvider();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.9";
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance,
            services.GetRequiredService<IOptions<ForwardedHeadersOptions>>());
        await middleware.Invoke(context);
        Assert.Equal(expected, context.Connection.RemoteIpAddress!.ToString());
    }
}
