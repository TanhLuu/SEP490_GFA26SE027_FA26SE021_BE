using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

/// <summary>Data migrations run on the schema they were written for, so rows are inserted with SQL after stepping back.</summary>
public sealed class InvoiceFlattenMigrationTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    internal const string BeforeFlatten = "20261109142645_RemoveChargeRules";
    internal const string Flatten = "20261109143558_FlattenInvoicePayments";

    [Fact(DisplayName = "IT-BILL-012: Flatten migration rejects multiple lines, then preserves invoice price and transaction ownership")]
    public async Task Guards_and_backfill_preserve_financial_data()
    {
        await using var db = fixture.Open();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforeFlatten);
        var (invoice, payment) = (Guid.NewGuid(), Guid.NewGuid());
        var channel = await InsertPaidInvoiceAsync(db, invoice, payment);

        var extra = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "InvoiceLine" (invoice_line_id,invoice_id,description_snapshot,quantity,unit_price,amount,source_type) VALUES ({extra},{invoice},'Extra',1,10000,10000,'EVENT')
            """);
        var lines = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(Flatten));
        Assert.Contains("exactly one line", lines.MessageText);
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"InvoiceLine\" WHERE invoice_line_id={extra}");

        await migrator.MigrateAsync(Flatten);
        var restored = await db.Invoices.SingleAsync(i => i.InvoiceId == invoice);
        Assert.Equal("Historical price", restored.Description);
        Assert.Equal("CHARGE_RULE", restored.PriceSourceType);
        Assert.Equal(10000m, restored.PaidAmount);
        Assert.Equal(invoice, await db.Database.SqlQuery<Guid>($"SELECT invoice_id AS \"Value\" FROM \"PaymentTransaction\" WHERE payment_transaction_id={payment}").SingleAsync());
        Assert.NotEqual(Guid.Empty, channel);
    }

    /// <summary>A PAID membership invoice of 10,000 with one line, one PayOS transaction and its allocation (pre-flatten schema).</summary>
    internal static async Task<Guid> InsertPaidInvoiceAsync(DbContext db, Guid invoice, Guid payment)
    {
        var (tenant, channel) = (Guid.NewGuid(), Guid.NewGuid());
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Invoice" (invoice_id,tenant_id,payer_type,payer_id,payee_type,payee_id,source_type,source_id,invoice_number,subtotal,discount_amount,total_amount,paid_amount,status,created_at,updated_at,version)
            VALUES ({invoice},{tenant},'COMPANY',{Guid.NewGuid()},'TENANT',{tenant},'MEMBERSHIP_FEE',{Guid.NewGuid()},{invoice.ToString("N")},10000,0,10000,10000,'PAID',now(),now(),1);
            INSERT INTO "InvoiceLine" (invoice_line_id,invoice_id,description_snapshot,quantity,unit_price,amount,source_type,source_id) VALUES ({Guid.NewGuid()},{invoice},'Historical price',1,10000,10000,'CHARGE_RULE',{Guid.NewGuid()});
            INSERT INTO "PaymentChannel" (payment_channel_id,code,display_name,provider_code,channel_type,status) VALUES ({channel},{channel.ToString("N")[..20]},'Fixture','PAYOS','ONLINE_GATEWAY','ACTIVE');
            INSERT INTO "PaymentTransaction" (payment_transaction_id,payment_channel_id,transaction_type,amount,status,created_at) VALUES ({payment},{channel},'PAYMENT',10000,'SUCCEEDED',now());
            INSERT INTO "PaymentAllocation" (payment_allocation_id,payment_transaction_id,invoice_id,allocated_amount,allocated_at) VALUES ({Guid.NewGuid()},{payment},{invoice},10000,now());
            """);
        return channel;
    }
}

/// <summary>Own fixture: it needs a database without the flatten test's rows.</summary>
public sealed class PayoutMigrationTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-BILL-013: Payout migration stops on an open checkout, then keeps finished checkouts on a keyless INACTIVE account")]
    public async Task Payout_consolidation_keeps_history_without_keys()
    {
        await using var db = fixture.Open();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(InvoiceFlattenMigrationTests.BeforeFlatten);
        var (invoice, payment, intent) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var channel = await InvoiceFlattenMigrationTests.InsertPaidInvoiceAsync(db, invoice, payment);
        await migrator.MigrateAsync(InvoiceFlattenMigrationTests.Flatten);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PaymentIntent" (payment_intent_id,invoice_id,payment_channel_id,client_request_id,requested_amount,status,destination_reference_snapshot,created_at,updated_at)
            VALUES ({intent},{invoice},{channel},{Guid.NewGuid()},10000,'PENDING','MERCHANT-T1',now(),now());
            UPDATE "PaymentTransaction" SET payment_intent_id={intent} WHERE payment_transaction_id={payment};
            """);

        var open = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync());
        Assert.Contains("open checkouts", open.MessageText);

        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"PaymentIntent\" SET status='SUCCEEDED' WHERE payment_intent_id={intent}");
        await migrator.MigrateAsync();
        var account = await db.PayoutAccounts.SingleAsync(a => a.PayoutAccountId == db.PaymentIntents.Single(i => i.PaymentIntentId == intent).PayoutAccountId);
        Assert.Equal(("TENANT", "MERCHANT-T1", 0), (account.ScopeType, account.MerchantId, account.CredentialCiphertext.Length));
        Assert.Equal(account.PayoutAccountId, (await db.PaymentTransactions.SingleAsync(t => t.PaymentTransactionId == payment)).PayoutAccountId);
    }
}
