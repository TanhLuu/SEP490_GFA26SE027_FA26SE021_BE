using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Npgsql;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

// Feature 9 "Invoices, PayOS payments and receiving accounts" of the Test Report.
public sealed class InvoiceIsolationTests(BillingDatabase fixture) : IClassFixture<BillingDatabase>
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
        InvoiceNumber = "IT-" + Guid.NewGuid().ToString("N"),
        Description = "Membership fee", PriceSourceType = "MEMBERSHIP_PACKAGE_VERSION", PriceSourceId = Guid.NewGuid(),
        Subtotal = 10000,
        TotalAmount = 10000,
        Status = InvoiceStatus.DRAFT,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };

    [Fact(DisplayName = "IT-BILLING-003: A database session scoped to one association reads its own invoices and none of another association")]
    public async Task IT_BILLING_003_InvoicesAreIsolatedByAssociation()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await using (var db = fixture.Open())
        {
            db.AddRange(Invoice(a), Invoice(b));
            await db.SaveChangesAsync();
        }

        var role = "it_role_" + Guid.NewGuid().ToString("N");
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
}
