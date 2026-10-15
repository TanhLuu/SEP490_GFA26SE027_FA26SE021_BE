using System.Reflection;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class AuditSearchTests
{
    [Fact]
    public void KeywordIsTranslatedOnServerBeforePagingAndKeepsTenantBoundary()
    {
        // SQL generation only. No connection is opened and no database is created.
        using var db = new InsightsAuditDbContext(new DbContextOptionsBuilder<InsightsAuditDbContext>()
            .UseNpgsql("Host=unused.invalid;Database=unused;Username=unused").Options);
        var store = new ReportingStore(db, null!, TimeProvider.System, new ConfigurationBuilder().Build());
        var query = typeof(ReportingStore).GetMethod("AuditQuery", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var now = DateTimeOffset.UtcNow; var tenant = Guid.NewGuid();
        var filter = new AuditFilter(now.AddDays(-1), now, Search: "LOGIN");
        var rows = (IQueryable<AuditEvent>)query.Invoke(store, [tenant, filter])!;
        var sql = rows.Skip(50).Take(50).ToQueryString();
        Assert.Contains("tenant_id", sql); Assert.Contains(tenant.ToString(), sql);
        Assert.Contains("lower(", sql); Assert.Contains("login", sql); Assert.Contains("OFFSET", sql);
        // Export uses this same query, without Skip/Take from the page's filter.
        var exportSql = rows.Take(5001).ToQueryString();
        Assert.Contains("login", exportSql); Assert.DoesNotContain("OFFSET", exportSql);
    }
    [Fact]
    public void OverlongSearchIsRejectedBeforeStoreAccess()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Throws<InsightsFailure>(() => ReportingService.Validate(new(now.AddDays(-1), now, Search: new string('x', 201))));
    }
}
