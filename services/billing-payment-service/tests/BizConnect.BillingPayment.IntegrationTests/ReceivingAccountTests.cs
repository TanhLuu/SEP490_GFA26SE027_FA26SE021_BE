using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Npgsql;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

// Feature 9 "Invoices, PayOS payments and receiving accounts" of the Test Report.
public sealed class ReceivingAccountTests(BillingDatabase fixture) : IClassFixture<BillingDatabase>
{
    private static PayoutAccount Account(Guid? tenant, ActiveStatus status, PayoutReviewStatus review) => new()
    {
        PayoutAccountId = Guid.NewGuid(), ScopeType = tenant is null ? "PLATFORM" : "TENANT", TenantId = tenant, MerchantId = "M-" + Guid.NewGuid().ToString("N")[..8],
        CredentialCiphertext = new byte[32], CredentialKeyVersion = "test", Status = status, ReviewStatus = review,
        BankBin = "970436", BankName = "Vietcombank", AccountNumber = "0123456789", AccountHolder = "HIEP HOI",
        SubmittedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow, Version = Guid.NewGuid()
    };

    [Fact(DisplayName = "IT-BILLING-004: PostgreSQL refuses an unapproved or locked receiving account and a second pending request of one association")]
    public async Task IT_BILLING_004_ReceivingAccountNeedsApproval()
    {
        var tenant = Guid.NewGuid();
        await using (var db = fixture.Open())
        {
            db.PayoutAccounts.Add(Account(tenant, ActiveStatus.ACTIVE, PayoutReviewStatus.PENDING));
            await BillingDatabase.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        }
        await using (var db = fixture.Open())
        {
            db.PayoutAccounts.Add(Account(tenant, ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING));
            await db.SaveChangesAsync();
            db.PayoutAccounts.Add(Account(tenant, ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING));
            await BillingDatabase.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
        }
        await using (var db = fixture.Open())
        {
            // A locked account cannot receive money.
            var locked = Account(Guid.NewGuid(), ActiveStatus.ACTIVE, PayoutReviewStatus.APPROVED);
            locked.LockedAt = DateTimeOffset.UtcNow;
            db.PayoutAccounts.Add(locked);
            await BillingDatabase.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        }
        await using (var db = fixture.Open())
        {
            // Another association may have its own pending request at the same time.
            db.PayoutAccounts.Add(Account(Guid.NewGuid(), ActiveStatus.INACTIVE, PayoutReviewStatus.PENDING));
            await db.SaveChangesAsync();
        }
    }
}
