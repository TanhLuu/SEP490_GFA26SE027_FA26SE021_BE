using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
using BizConnect.Report5;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

/// <summary>Receiving accounts need a Super Admin's approval: schema guarantees, data kept by the migration, and tenant isolation.</summary>
public sealed class PayoutReviewPersistenceTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private const string BeforeReview = "20261109153533_ConsolidatePayoutAccounts";

    private static PayoutAccount Account(Guid? tenant, ActiveStatus status, PayoutReviewStatus review) => new()
    {
        PayoutAccountId = Guid.NewGuid(), ScopeType = tenant is null ? "PLATFORM" : "TENANT", TenantId = tenant, MerchantId = "M-" + Guid.NewGuid().ToString("N")[..8],
        CredentialCiphertext = new byte[32], CredentialKeyVersion = "test", Status = status, ReviewStatus = review,
        BankBin = "970436", BankName = "Vietcombank", AccountNumber = "0123456789", AccountHolder = "HIEP HOI",
        SubmittedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow, Version = Guid.NewGuid()
    };

    [Fact(DisplayName = "IT-BILL-014: Review migration keeps existing accounts receiving as APPROVED and leaves no default for new rows")]
    public async Task Migration_approves_existing_accounts()
    {
        await using var db = fixture.Open();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforeReview);
        var (id, tenant) = (Guid.NewGuid(), Guid.NewGuid());
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PayoutAccount" (payout_account_id,scope_type,tenant_id,merchant_id,credential_ciphertext,credential_key_version,status,created_at,updated_at,version)
            VALUES ({id},'TENANT',{tenant},'MERCHANT-OLD',decode(repeat('ab',32),'hex'),'v1','ACTIVE',now(),now(),gen_random_uuid())
            """);

        await migrator.MigrateAsync();

        var account = await db.PayoutAccounts.AsNoTracking().SingleAsync(a => a.PayoutAccountId == id);
        Assert.Equal((ActiveStatus.ACTIVE, PayoutReviewStatus.APPROVED, (string?)null), (account.Status, account.ReviewStatus, account.AccountNumber));
        Assert.Null(await fixture.Scalar("SELECT column_default FROM information_schema.columns WHERE table_name='PayoutAccount' AND column_name='review_status'") as string);
    }

    [Fact(DisplayName = "IT-BILL-015: PostgreSQL refuses a receiving account that is not approved and a second pending request of one association")]
    public async Task Schema_guards_review_rules()
    {
        var tenant = Guid.NewGuid();
        await using (var db = fixture.Open())
        {
            db.PayoutAccounts.Add(Account(tenant, ActiveStatus.ACTIVE, PayoutReviewStatus.PENDING));
            await Report5Postgres<Infrastructure.Persistence.BillingPaymentDbContext>.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        }
        await using (var db = fixture.Open())
        {
            db.PayoutAccounts.Add(Account(tenant, ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING));
            await db.SaveChangesAsync();
            db.PayoutAccounts.Add(Account(tenant, ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING));
            await Report5Postgres<Infrastructure.Persistence.BillingPaymentDbContext>.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
        }
        await using (var db = fixture.Open())
        {
            // A locked account cannot receive money.
            var locked = Account(Guid.NewGuid(), ActiveStatus.ACTIVE, PayoutReviewStatus.APPROVED);
            locked.LockedAt = DateTimeOffset.UtcNow;
            db.PayoutAccounts.Add(locked);
            await Report5Postgres<Infrastructure.Persistence.BillingPaymentDbContext>.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        }
        await using (var db = fixture.Open())
        {
            // Another association may have its own pending request at the same time.
            db.PayoutAccounts.Add(Account(Guid.NewGuid(), ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING));
            await db.SaveChangesAsync();
        }
    }

    [Fact(DisplayName = "IT-BILL-016: Review queue lists every association system-wide; a tenant session sees only its own receiving accounts")]
    public async Task Queue_and_tenant_isolation()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        await using (var db = fixture.Open())
        {
            db.PayoutAccounts.AddRange(Account(a, ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING), Account(b, ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING), Account(null, ActiveStatus.INACTIVE, PayoutReviewStatus.APPROVED));
            await db.SaveChangesAsync();
            var store = new PayoutAccountStore(db);
            var queue = await store.ListAsync(null, PayoutReviewStatus.PENDING, 200, default, everyTenant: true);
            Assert.Contains(queue, x => x.TenantId == a);
            Assert.Contains(queue, x => x.TenantId == b);
            Assert.DoesNotContain(queue, x => x.TenantId is null);
            Assert.All(await store.ListAsync(null, null, 200, default), x => Assert.Null(x.TenantId));
            Assert.All(await store.ListAsync(a, null, 200, default), x => Assert.Equal(a, x.TenantId));
        }

        var role = "r5_" + Guid.NewGuid().ToString("N");
        await using var c = new NpgsqlConnection(fixture.ConnectionString);
        await c.OpenAsync();
        try
        {
            await using (var setup = new NpgsqlCommand($"CREATE ROLE \"{role}\" NOLOGIN NOSUPERUSER NOBYPASSRLS; GRANT USAGE ON SCHEMA public TO \"{role}\"; GRANT SELECT ON ALL TABLES IN SCHEMA public TO \"{role}\"; SET ROLE \"{role}\"", c))
                await setup.ExecuteNonQueryAsync();
            await using (var scope = new NpgsqlCommand("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',@tenant,false)", c))
            {
                scope.Parameters.AddWithValue("tenant", a.ToString());
                await scope.ExecuteNonQueryAsync();
            }
            await using (var other = new NpgsqlCommand("SELECT count(*) FROM \"PayoutAccount\" WHERE tenant_id=@tenant", c))
            {
                other.Parameters.AddWithValue("tenant", b);
                Assert.Equal(0L, await other.ExecuteScalarAsync());
            }
            await using (var own = new NpgsqlCommand("SELECT count(*) FROM \"PayoutAccount\" WHERE tenant_id=@tenant", c))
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
