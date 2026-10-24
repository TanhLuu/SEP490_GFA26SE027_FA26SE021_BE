using System.Net;
using System.Net.Http.Json;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Invoices;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class AssociationBillingOverviewTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task OverviewAndOverdueListUseAllTenantReceivablesAndVietnamPaymentMonths()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var now = new DateTimeOffset(2026, 10, 1, 1, 0, 0, TimeSpan.Zero);
        Invoice Invoice(Guid tenant, InvoiceStatus status, decimal amount, DateTimeOffset? paidAt = null,
            InvoiceSourceType source = InvoiceSourceType.MEMBERSHIP_FEE) => new()
        {
            InvoiceId = Guid.NewGuid(), TenantId = tenant, InvoiceNumber = "OV-" + Guid.NewGuid().ToString("N"),
            SourceType = source, SourceId = Guid.NewGuid(), PayerType = source == InvoiceSourceType.PLATFORM_SUBSCRIPTION ? PayerType.TENANT : PayerType.COMPANY,
            PayerId = source == InvoiceSourceType.PLATFORM_SUBSCRIPTION ? tenant : Guid.NewGuid(),
            PayeeType = source == InvoiceSourceType.PLATFORM_SUBSCRIPTION ? PayeeType.PLATFORM : PayeeType.TENANT,
            PayeeId = source == InvoiceSourceType.PLATFORM_SUBSCRIPTION ? null : tenant,
            Subtotal = amount, TotalAmount = amount, PaidAmount = status == InvoiceStatus.PAID ? amount : 0,
            Status = status, DueAt = now.AddHours(-1), IssuedAt = now.AddDays(-2), PaidAt = paidAt,
            CreatedAt = now.AddDays(-2), UpdatedAt = now, Version = 1
        };
        await using var db = database.OpenContext();
        db.Invoices.AddRange(
            Invoice(BillingApi.TenantA, InvoiceStatus.PAID, 100, now.AddHours(-8).AddMinutes(-1)),
            Invoice(BillingApi.TenantA, InvoiceStatus.PAID, 200, now.AddHours(-8), InvoiceSourceType.EVENT_FEE),
            Invoice(BillingApi.TenantA, InvoiceStatus.ISSUED, 300),
            Invoice(BillingApi.TenantA, InvoiceStatus.VOID, 400),
            Invoice(BillingApi.TenantA, InvoiceStatus.DRAFT, 500),
            Invoice(BillingApi.TenantB, InvoiceStatus.PAID, 10000, now.AddDays(-1)),
            Invoice(BillingApi.TenantA, InvoiceStatus.PAID, 600, now.AddDays(-1), InvoiceSourceType.PLATFORM_SUBSCRIPTION));
        await db.SaveChangesAsync();
        var report = await new AssociationBillingOverviewStore(db).ReadAsync(BillingApi.TenantA, now, default);
        Assert.Equal(5, report.InvoiceCount); Assert.Equal(2, report.PaidCount); Assert.Equal(1, report.OverdueCount);
        Assert.Equal(300m, report.CollectedAmount);
        Assert.Equal(6, report.Months.Count);
        Assert.Equal(100m, report.Months.Single(m => m.Year == 2026 && m.Month == 9).Amount);
        Assert.Equal(200m, report.Months.Single(m => m.Year == 2026 && m.Month == 10).Amount);
        var overdue = await new InvoiceStore(db, new Clock(now)).ListAsync(new InvoiceQuery { OverdueOnly = true, PageSize = 1 }, BillingApi.TenantA, default);
        Assert.Equal(1, overdue.Total); Assert.Equal(300m, Assert.Single(overdue.Items).TotalAmount);
        var empty = await new AssociationBillingOverviewStore(db).ReadAsync(Guid.NewGuid(), now, default);
        Assert.Equal(0, empty.InvoiceCount); Assert.All(empty.Months, month => Assert.Equal(0m, month.Amount));
        Assert.Equal(7, await db.Invoices.CountAsync());
        await using var api = new BillingApi(database); using var admin = api.Client();
        var uri = "/api/billing/invoices/overview?tenantId=";
        Assert.True((await admin.GetAsync(uri + BillingApi.TenantA)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(uri + BillingApi.TenantB)).StatusCode);
        using var custom = api.Client("custom");
        Assert.Equal(HttpStatusCode.Forbidden, (await custom.GetAsync(uri + BillingApi.TenantA)).StatusCode);
        using var anonymous = api.Client(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(uri + BillingApi.TenantA)).StatusCode);
    }
    private sealed class Clock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
}
