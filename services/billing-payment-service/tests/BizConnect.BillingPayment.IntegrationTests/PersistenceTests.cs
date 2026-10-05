using System.Text.Json;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PersistenceTests(PostgreSqlFixture fixture)
{
    private static readonly string[] Tables =
    [
        "ChargeRule", "Invoice", "InvoiceLine", "InvoiceStatusHistory", "PaymentChannel",
        "PaymentIntent", "PaymentTransaction", "PaymentAllocation", "PaymentWebhookEvent",
        "Receipt", "Refund", "ReconciliationBatch", "ReconciliationItem", "PaymentReminder",
        "InboxMessage", "OutboxMessage", "TenantPaymentConfiguration"
    ];

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task InitialSchema_ExactShapeAndConstraints_RollbackAndReapply()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        Assert.StartsWith("18.", await database.ScalarAsync<string>("SHOW server_version"));
        Assert.Equal("billing_persistence_test", await database.ScalarAsync<string>("SELECT current_user"));
        var tables = await database.StringsAsync("SELECT table_name FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory' ORDER BY table_name");
        Assert.Equal(Tables.OrderBy(x => x), tables);
        Assert.Equal(164L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name<>'__EFMigrationsHistory'"));
        Assert.Equal(17L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE contype='f' AND connamespace='public'::regnamespace"));
        Assert.Equal(17L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE contype='f' AND connamespace='public'::regnamespace AND confdeltype='r'"));
        Assert.Equal(40L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE contype='c' AND connamespace='public'::regnamespace"));
        Assert.Equal(10L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_index i JOIN pg_class t ON t.oid=i.indrelid WHERE t.relnamespace='public'::regnamespace AND t.relname<>'__EFMigrationsHistory' AND i.indisunique AND NOT i.indisprimary"));
        Assert.Equal(4L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_index i JOIN pg_class t ON t.oid=i.indrelid WHERE t.relnamespace='public'::regnamespace AND i.indisunique AND i.indpred IS NOT NULL"));
        Assert.Equal(3L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND data_type='jsonb'"));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_type WHERE typnamespace='public'::regnamespace AND typtype='e'"));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint c JOIN unnest(c.conkey) k(attnum) ON TRUE JOIN pg_attribute a ON a.attrelid=c.conrelid AND a.attnum=k.attnum WHERE c.contype='f' AND c.connamespace='public'::regnamespace AND a.attname IN ('tenant_id','payer_id','payee_id','source_id','source_ref_id','requested_by_account_id','changed_by_id','aggregate_id')"));
        Assert.False(db.Database.HasPendingModelChanges());
        var migration = Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.EndsWith("_InitialBillingPaymentSchema", migration);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("0");
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory'"));
        await migrator.MigrateAsync(migration);
        Assert.Equal(17L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory'"));
        Assert.Equal(164L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name<>'__EFMigrationsHistory'"));
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task MoMoOnlyAndFinancialPartyRules_RejectUnsupportedValuesAndInvalidAmounts()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var seed = await Seed(database);
        foreach (var sql in new[]
        {
            """UPDATE "PaymentChannel" SET provider_code='VNPAY'""",
            """UPDATE "PaymentChannel" SET channel_type='MANUAL_BANK_TRANSFER'""",
            """UPDATE "PaymentChannel" SET status='UNKNOWN'""",
            """UPDATE "TenantPaymentConfiguration" SET verification_method='MANUAL'""",
            """UPDATE "TenantPaymentConfiguration" SET destination_type='BANK_ACCOUNT'""",
            """UPDATE "Invoice" SET source_type='B2B_ORDER'""",
            """UPDATE "Invoice" SET source_type='PLATFORM_SUBSCRIPTION'""",
            """UPDATE "Invoice" SET payer_type='TENANT'""",
            """UPDATE "Invoice" SET payee_id=NULL""",
            """UPDATE "Invoice" SET paid_amount=-1""",
            """UPDATE "PaymentIntent" SET requested_amount=0""",
            """UPDATE "PaymentTransaction" SET amount=0"""
        }) await Rejected(database, sql, PostgresErrorCodes.CheckViolation);
        await database.ExecuteAsync("""UPDATE "Invoice" SET source_type='PLATFORM_SUBSCRIPTION',payer_type='TENANT',payee_type='PLATFORM',payee_id=NULL""");
        await database.ExecuteAsync($"""UPDATE "Invoice" SET source_type='EVENT_FEE',payer_type='COMPANY',payee_type='TENANT',payee_id='{seed.TenantId}'""");
        await database.ExecuteAsync("""UPDATE "Invoice" SET source_type='MEMBERSHIP_FEE'""");
        await using var db = database.OpenContext();
        db.ChargeRules.Add(new ChargeRule { ChargeRuleId=Guid.NewGuid(), TenantId=seed.TenantId, ChargeType=ChargeType.MEMBERSHIP_FEE,
            SourceRefId=Guid.NewGuid(), Amount=10m, Currency="VND", BillingCycle=BillingCycle.ONE_TIME, Status=ActiveStatus.ACTIVE, EffectiveFrom=DateTimeOffset.UtcNow, CreatedAt=DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        await Rejected(database, """UPDATE "ChargeRule" SET amount=0""", PostgresErrorCodes.CheckViolation);
        await Rejected(database, """UPDATE "ChargeRule" SET effective_to=effective_from""", PostgresErrorCodes.CheckViolation);
        await Rejected(database, """UPDATE "ChargeRule" SET charge_type='PLATFORM_SUBSCRIPTION'""", PostgresErrorCodes.CheckViolation);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task IdempotencyAndDestinationIndexes_RejectDuplicatesAllowNullReferences()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var seed = await Seed(database);
        await Rejected(database, """
            INSERT INTO "PaymentIntent" (payment_intent_id,invoice_id,payment_channel_id,client_request_id,requested_amount,currency,status,created_at,updated_at)
            SELECT gen_random_uuid(),invoice_id,payment_channel_id,client_request_id,requested_amount,currency,status,created_at,updated_at FROM "PaymentIntent"
            """, PostgresErrorCodes.UniqueViolation);
        await Rejected(database, """
            INSERT INTO "PaymentIntent" (payment_intent_id,invoice_id,payment_channel_id,client_request_id,provider_reference,requested_amount,currency,status,created_at,updated_at)
            SELECT gen_random_uuid(),invoice_id,payment_channel_id,gen_random_uuid(),provider_reference,requested_amount,currency,status,created_at,updated_at FROM "PaymentIntent"
            """, PostgresErrorCodes.UniqueViolation);
        await database.ExecuteAsync("""
            INSERT INTO "PaymentIntent" (payment_intent_id,invoice_id,payment_channel_id,client_request_id,requested_amount,currency,status,created_at,updated_at)
            SELECT gen_random_uuid(),invoice_id,payment_channel_id,gen_random_uuid(),requested_amount,currency,status,created_at,updated_at FROM "PaymentIntent";
            INSERT INTO "PaymentIntent" (payment_intent_id,invoice_id,payment_channel_id,client_request_id,requested_amount,currency,status,created_at,updated_at)
            SELECT gen_random_uuid(),invoice_id,payment_channel_id,gen_random_uuid(),requested_amount,currency,status,created_at,updated_at FROM "PaymentIntent" LIMIT 1
            """);
        await Rejected(database, """
            INSERT INTO "PaymentTransaction" (payment_transaction_id,payment_channel_id,provider_transaction_id,transaction_type,amount,currency,status,created_at)
            SELECT gen_random_uuid(),payment_channel_id,provider_transaction_id,transaction_type,amount,currency,status,created_at FROM "PaymentTransaction"
            """, PostgresErrorCodes.UniqueViolation);
        await Rejected(database, """
            INSERT INTO "TenantPaymentConfiguration" (tenant_payment_configuration_id,tenant_id,payment_channel_id,destination_type,destination_reference,verification_method,is_default,status,created_at,updated_at)
            SELECT gen_random_uuid(),tenant_id,payment_channel_id,destination_type,destination_reference,verification_method,TRUE,'ACTIVE',created_at,updated_at FROM "TenantPaymentConfiguration"
            """, PostgresErrorCodes.UniqueViolation);
        await database.ExecuteAsync("""
            INSERT INTO "TenantPaymentConfiguration" (tenant_payment_configuration_id,tenant_id,payment_channel_id,destination_type,destination_reference,verification_method,is_default,status,created_at,updated_at)
            SELECT gen_random_uuid(),tenant_id,payment_channel_id,destination_type,destination_reference,verification_method,TRUE,'INACTIVE',created_at,updated_at FROM "TenantPaymentConfiguration"
            """);
        var inactive = await database.ScalarAsync<Guid>("""SELECT tenant_payment_configuration_id FROM "TenantPaymentConfiguration" WHERE status='INACTIVE'""");
        await Rejected(database, $"""UPDATE "TenantPaymentConfiguration" SET status='ACTIVE' WHERE tenant_payment_configuration_id='{inactive}'""", PostgresErrorCodes.UniqueViolation);
        await database.ExecuteAsync($"""UPDATE "TenantPaymentConfiguration" SET is_default=FALSE,status='ACTIVE' WHERE tenant_payment_configuration_id='{inactive}'""");
        await using var db = database.OpenContext();
        db.PaymentAllocations.Add(new PaymentAllocation { PaymentAllocationId=Guid.NewGuid(), PaymentTransactionId=seed.TransactionId, InvoiceId=seed.InvoiceId, AllocatedAmount=10m, AllocatedAt=DateTimeOffset.UtcNow });
        db.Refunds.Add(new Refund { RefundId=Guid.NewGuid(), InvoiceId=seed.InvoiceId, OriginalTransactionId=seed.TransactionId, RequestedByAccountId=Guid.NewGuid(), Amount=1m, Reason="Fixture", Status=RefundStatus.REQUESTED, ProviderRefundId="fixture-refund", RequestedAt=DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        await Rejected(database, """
            INSERT INTO "PaymentAllocation" SELECT gen_random_uuid(),payment_transaction_id,invoice_id,allocated_amount,allocated_at FROM "PaymentAllocation"
            """, PostgresErrorCodes.UniqueViolation);
        await Rejected(database, """
            INSERT INTO "Refund" (refund_id,invoice_id,original_transaction_id,requested_by_account_id,amount,reason,status,provider_refund_id,requested_at)
            SELECT gen_random_uuid(),invoice_id,original_transaction_id,requested_by_account_id,amount,reason,status,provider_refund_id,requested_at FROM "Refund"
            """, PostgresErrorCodes.UniqueViolation);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ProviderEventsAndInboxOutbox_RoundTripJsonAndProtectFinancialReferences()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var seed = await Seed(database);
        var webhookId=Guid.NewGuid(); var inboxId=Guid.NewGuid(); var outboxId=Guid.NewGuid();
        await using (var db = database.OpenContext())
        {
            db.PaymentWebhookEvents.Add(new PaymentWebhookEvent { PaymentWebhookEventId=webhookId, ProviderCode=PaymentProvider.MOMO, ProviderEventId="fixture-event",
                EventType="fixture", Payload="""{"marker":"webhook","nested":{"amount":10}}""", SignatureValid=true, ReceivedAt=DateTimeOffset.UtcNow, Status=WebhookStatus.RECEIVED });
            db.InboxMessages.Add(new InboxMessage { EventId=inboxId, EventType="fixture", ProducerService="fixture", PayloadVersion=1,
                Payload="""{"marker":"inbox"}""", OccurredAt=DateTimeOffset.UtcNow, ReceivedAt=DateTimeOffset.UtcNow, Status=InboxStatus.PENDING });
            db.OutboxMessages.Add(new OutboxMessage { EventId=outboxId, EventType="fixture", PayloadVersion=1,
                Payload="""{"marker":"outbox"}""", OccurredAt=DateTimeOffset.UtcNow, Status=OutboxStatus.PENDING });
            await db.SaveChangesAsync();
        }
        await using (var db = database.OpenContext())
        {
            Assert.Equal("webhook", JsonDocument.Parse((await db.PaymentWebhookEvents.SingleAsync()).Payload).RootElement.GetProperty("marker").GetString());
            Assert.Equal("inbox", JsonDocument.Parse((await db.InboxMessages.SingleAsync()).Payload).RootElement.GetProperty("marker").GetString());
            Assert.Equal("outbox", JsonDocument.Parse((await db.OutboxMessages.SingleAsync()).Payload).RootElement.GetProperty("marker").GetString());
        }
        await Rejected(database, """
            INSERT INTO "PaymentWebhookEvent" SELECT gen_random_uuid(),provider_code,provider_event_id,event_type,payload,signature_valid,received_at,processed_at,status FROM "PaymentWebhookEvent"
            """, PostgresErrorCodes.UniqueViolation);
        await Rejected(database, """UPDATE "PaymentWebhookEvent" SET provider_code='OTHER'""", PostgresErrorCodes.CheckViolation);
        await Rejected(database, """INSERT INTO "InboxMessage" SELECT * FROM "InboxMessage" """, PostgresErrorCodes.UniqueViolation);
        await Rejected(database, """UPDATE "PaymentIntent" SET invoice_id=gen_random_uuid()""", PostgresErrorCodes.ForeignKeyViolation);
        var error = await Assert.ThrowsAsync<PostgresException>(() => database.ExecuteAsync($"""DELETE FROM "Invoice" WHERE invoice_id='{seed.InvoiceId}'"""));
        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
        await database.ExecuteAsync($"""
            INSERT INTO "ReconciliationBatch" VALUES (gen_random_uuid(),'MOMO',now(),now()+interval '1 day','OPEN',now(),NULL)
            """);
        await Rejected(database, """UPDATE "ReconciliationBatch" SET provider_code='OTHER'""", PostgresErrorCodes.CheckViolation);
        await Rejected(database, """UPDATE "ReconciliationBatch" SET period_end=period_start""", PostgresErrorCodes.CheckViolation);
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task InvoiceVersion_AdvancesOnUpdatesAndRejectsStaleWriter()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var seed = await Seed(database);
        await using var first = database.OpenContext();
        await using var stale = database.OpenContext();
        var current = await first.Invoices.SingleAsync(x => x.InvoiceId==seed.InvoiceId);
        var old = await stale.Invoices.SingleAsync(x => x.InvoiceId==seed.InvoiceId);
        Assert.Equal(0, current.Version);
        current.Status=InvoiceStatus.ISSUED;
        await first.SaveChangesAsync();
        Assert.Equal(1, current.Version);
        old.Status=InvoiceStatus.VOID;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());
        await using var next = database.OpenContext();
        var invoice = await next.Invoices.SingleAsync();
        Assert.Equal(InvoiceStatus.ISSUED, invoice.Status); Assert.Equal(1, invoice.Version);
        invoice.Status=InvoiceStatus.OVERDUE;
        next.SaveChanges();
        Assert.Equal(2, invoice.Version);
        await next.Entry(invoice).ReloadAsync();
        Assert.Equal(2, invoice.Version);
    }

    private static async Task Rejected(TestDatabase db, string sql, string code) =>
        Assert.Equal(code, (await Assert.ThrowsAsync<PostgresException>(() => db.ExecuteAsync(sql))).SqlState);

    private sealed record SeedIds(Guid TenantId, Guid InvoiceId, Guid TransactionId);
    private static async Task<SeedIds> Seed(TestDatabase database)
    {
        var now=DateTimeOffset.UtcNow; var tenant=Guid.NewGuid(); var invoice=Guid.NewGuid(); var channel=Guid.NewGuid();
        var configuration=Guid.NewGuid(); var intent=Guid.NewGuid(); var transaction=Guid.NewGuid();
        await using var db = database.OpenContext();
        db.PaymentChannels.Add(new PaymentChannel { PaymentChannelId=channel, Code="MOMO", ProviderCode=PaymentProvider.MOMO, ChannelType=PaymentChannelType.ONLINE_GATEWAY, DisplayName="MoMo fixture", Status=ActiveStatus.ACTIVE });
        db.TenantPaymentConfigurations.Add(new TenantPaymentConfiguration { TenantPaymentConfigurationId=configuration, TenantId=tenant, PaymentChannelId=channel, DestinationType=DestinationType.MERCHANT_ACCOUNT, DestinationReference="fixture-merchant", SecretReference="fixture-secret-reference-only", VerificationMethod=VerificationMethod.WEBHOOK, IsDefault=true, Status=ActiveStatus.ACTIVE, CreatedAt=now, UpdatedAt=now });
        db.Invoices.Add(new Invoice { InvoiceId=invoice, TenantId=tenant, PayerType=PayerType.COMPANY, PayerId=Guid.NewGuid(), PayeeType=PayeeType.TENANT, PayeeId=tenant, SourceType=InvoiceSourceType.MEMBERSHIP_FEE, SourceId=Guid.NewGuid(), InvoiceNumber="FIXTURE-"+Guid.NewGuid().ToString("N"), Currency="VND", Subtotal=100m, TotalAmount=100m, Status=InvoiceStatus.DRAFT, CreatedAt=now, UpdatedAt=now });
        db.PaymentIntents.Add(new PaymentIntent { PaymentIntentId=intent, InvoiceId=invoice, PaymentChannelId=channel, TenantPaymentConfigurationId=configuration, ClientRequestId=Guid.NewGuid(), RequestedAmount=100m, Currency="VND", Status=PaymentIntentStatus.CREATED, ProviderReference="fixture-order", CreatedAt=now, UpdatedAt=now });
        db.PaymentTransactions.Add(new PaymentTransaction { PaymentTransactionId=transaction, PaymentIntentId=intent, PaymentChannelId=channel, ProviderTransactionId="fixture-trans", TransactionType=TransactionType.PAYMENT, Amount=100m, Currency="VND", Status=PaymentTransactionStatus.SUCCEEDED, CreatedAt=now });
        await db.SaveChangesAsync();
        return new(tenant,invoice,transaction);
    }
}