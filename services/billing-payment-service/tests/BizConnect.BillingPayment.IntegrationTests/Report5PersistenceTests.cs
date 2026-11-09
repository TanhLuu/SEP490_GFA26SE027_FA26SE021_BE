using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using BizConnect.Report5;
using System.Net;

namespace BizConnect.BillingPayment.IntegrationTests;
public sealed class Report5PersistenceTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private static Invoice Invoice(Guid? tenant = null) => new()
    {
        InvoiceId = Guid.NewGuid(),
        TenantId = tenant ?? Guid.NewGuid(),
        PayerId = Guid.NewGuid(),
        PayeeId = Guid.NewGuid(),
        PayerType = PayerType.COMPANY,
        PayeeType = PayeeType.TENANT,
        SourceType = InvoiceSourceType.MEMBERSHIP_FEE,
        SourceId = Guid.NewGuid(),
        InvoiceNumber = "R5-" + Guid.NewGuid().ToString("N"),
        Description = "Membership fee", PriceSourceType = "MEMBERSHIP_PACKAGE_VERSION", PriceSourceId = Guid.NewGuid(),
        Subtotal = 10000,
        TotalAmount = 10000,
        Status = InvoiceStatus.DRAFT,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };
    [Fact(DisplayName = "IT-BILL-001: PostgreSQL rejects partial settlement even when domain validation is bypassed")]
    public async Task Partial_settlement_cannot_be_persisted()
    {
        await using var db = fixture.Open();
        var invoice = Invoice();
        invoice.Status = InvoiceStatus.PAID;
        invoice.PaidAmount = 5000;
        db.Add(invoice);
        var error = await Report5Fixture.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        Assert.Equal("CK_Invoice_full_settlement", error.ConstraintName);
        await using var read = fixture.Open();
        Assert.False(await read.Invoices.AnyAsync(x => x.InvoiceId == invoice.InvoiceId));
    }

    [Fact(DisplayName = "IT-BILL-002: Two stale contexts cannot overwrite an invoice version")]
    public async Task Stale_invoice_write_is_rejected()
    {
        await using var first = fixture.Open();
        var invoice = Invoice();
        first.Add(invoice);
        await first.SaveChangesAsync();
        await using var second = fixture.Open();
        var stale = await second.Invoices.SingleAsync(x => x.InvoiceId == invoice.InvoiceId);
        invoice.DueAt = new DateTimeOffset(2026, 10, 30, 0, 0, 0, TimeSpan.Zero);
        await first.SaveChangesAsync();
        stale.DueAt = DateTimeOffset.UtcNow.AddDays(2);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        await using var read = fixture.Open();
        Assert.Equal(invoice.DueAt, (await read.Invoices.SingleAsync(x => x.InvoiceId == invoice.InvoiceId)).DueAt);
    }

    [Fact(DisplayName = "IT-BILL-003: Outbox insert failure rolls back the invoice in the same SaveChanges transaction")]
    public async Task Invalid_outbox_rolls_back_invoice()
    {
        await using var db = fixture.Open();
        var invoice = Invoice();
        db.Add(invoice);
        db.OutboxMessages.Add(new() { EventId = Guid.NewGuid(), EventType = "test.event", PayloadVersion = 1, Payload = "not-json", OccurredAt = DateTimeOffset.UtcNow, Status = OutboxStatus.PENDING });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        await using var read = fixture.Open();
        Assert.False(await read.Invoices.AnyAsync(x => x.InvoiceId == invoice.InvoiceId));
    }

    [Fact(DisplayName = "IT-BILL-004: Non-superuser PostgreSQL session reads its own tenant and cannot read another tenants invoices")]
    public async Task Rls_separates_invoice_tenants()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await using (var db = fixture.Open())
        {
            db.AddRange(Invoice(a), Invoice(b));
            await db.SaveChangesAsync();
        }

        var role = "r5_" + Guid.NewGuid().ToString("N");
        await using var c = new NpgsqlConnection(fixture.ConnectionString);
        await c.OpenAsync();
        try
        {
            await using (var setup = new NpgsqlCommand($"CREATE ROLE \"{role}\" NOLOGIN NOSUPERUSER NOBYPASSRLS; GRANT USAGE ON SCHEMA public TO \"{role}\"; GRANT SELECT,INSERT ON ALL TABLES IN SCHEMA public TO \"{role}\"; SET ROLE \"{role}\"", c))
                await setup.ExecuteNonQueryAsync();
            await using (var scope = new NpgsqlCommand("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',@tenant,false)", c))
            {
                scope.Parameters.AddWithValue("tenant", a.ToString());
                await scope.ExecuteNonQueryAsync();
            }

            await using (var query = new NpgsqlCommand("SELECT count(*) FROM \"Invoice\" WHERE tenant_id=@tenant", c))
            {
                query.Parameters.AddWithValue("tenant", b);
                Assert.Equal(0L, await query.ExecuteScalarAsync());
            }

            await using (var own = new NpgsqlCommand("SELECT count(*) FROM \"Invoice\" WHERE tenant_id=@tenant", c))
            {
                own.Parameters.AddWithValue("tenant", a);
                Assert.Equal(1L, await own.ExecuteScalarAsync());
            }
        }
        finally
        {
            await using var cleanup = new NpgsqlCommand($"RESET ROLE; DROP OWNED BY \"{role}\"; DROP ROLE \"{role}\"", c);
            await cleanup.ExecuteNonQueryAsync();
        }
    }

    [Fact(DisplayName = "IT-BILL-005: Anonymous client cannot read invoice or merchant configuration through real HTTP pipeline")]
    public async Task Api_protects_financial_data()
    {
        await using var api = fixture.Api();
        await api.AssertAnonymousDenied("/api/billing/invoices", "/api/admin/billing/payout-account");
    }

    private sealed class Identity(BillingIdentity identity) : IBillingIdentityVerifier
    {
        public Task<BillingIdentity?> VerifyAsync(string bearer, CancellationToken ct) => Task.FromResult<BillingIdentity?>(identity);
    }

    [Fact(DisplayName = "IT-BILL-006: Business invoice API filters by verified payer and rejects another payer or SA merchant access")]
    public async Task Business_scope_is_checked_after_trusted_identity()
    {
        var company = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var ownInvoice = Invoice(tenant);
        ownInvoice.PayerId = company;
        await using (var db = fixture.Open())
        {
            db.AddRange(ownInvoice, Invoice(tenant));
            await db.SaveChangesAsync();
        }

        await using var api = new Report5Api(fixture.ConnectionString, Report5Api.DirectoryFor("billing-payment-service", "BizConnect.BillingPayment.API"), s =>
        {
            s.RemoveAll<IBillingIdentityVerifier>();
            s.AddSingleton<IBillingIdentityVerifier>(new Identity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company)));
        });
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "fixture-identity");
        using (var scope = api.Services.CreateScope())
            Assert.Equal(new NpgsqlConnectionStringBuilder(fixture.ConnectionString).Database, new NpgsqlConnectionStringBuilder(scope.ServiceProvider.GetRequiredService<BizConnect.BillingPayment.Infrastructure.Persistence.BillingPaymentDbContext>().Database.GetConnectionString()).Database);
        using var own = await client.GetAsync($"/api/billing/invoices?tenantId={tenant}");
        Assert.True(own.StatusCode == HttpStatusCode.OK, $"{own.StatusCode}: {await own.Content.ReadAsStringAsync()} {string.Join("\n", api.Errors.Select(x => x.ToString()))}");
        var page = System.Text.Json.JsonDocument.Parse(await own.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal(ownInvoice.InvoiceId, page.GetProperty("items")[0].GetProperty("invoiceId").GetGuid());
        using var other = await client.GetAsync($"/api/billing/invoices?tenantId={tenant}&payerId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        using var platform = await client.GetAsync("/api/admin/billing/payout-account");
        Assert.Equal(HttpStatusCode.Forbidden, platform.StatusCode);
    }
}
