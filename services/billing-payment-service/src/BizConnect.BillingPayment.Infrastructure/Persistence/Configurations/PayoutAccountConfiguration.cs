using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class PayoutAccountConfiguration : IEntityTypeConfiguration<PayoutAccount>
{
    public void Configure(EntityTypeBuilder<PayoutAccount> b)
    {
        b.ToTable("PayoutAccount", t => {
            t.HasCheckConstraint("CK_PayoutAccount_scope", "(scope_type = 'PLATFORM' AND tenant_id IS NULL) OR (scope_type = 'TENANT' AND tenant_id IS NOT NULL AND tenant_id <> '00000000-0000-0000-0000-000000000000'::uuid)");
            t.HasCheckConstraint("CK_PayoutAccount_status", "status IN ('ACTIVE', 'INACTIVE')");
            t.HasCheckConstraint("CK_PayoutAccount_active_keys", "status <> 'ACTIVE' OR (octet_length(credential_ciphertext) >= 30 AND credential_key_version <> '')");
            t.HasCheckConstraint("CK_PayoutAccount_review_status", "review_status IN ('PENDING', 'APPROVED', 'REJECTED', 'WITHDRAWN')");
            // Only an approved account can receive money.
            t.HasCheckConstraint("CK_PayoutAccount_active_approved", "status <> 'ACTIVE' OR review_status = 'APPROVED'");
            // A locked account receives nothing.
            t.HasCheckConstraint("CK_PayoutAccount_locked_inactive", "locked_at IS NULL OR status = 'INACTIVE'");
        });
        b.HasKey(x => x.PayoutAccountId);
        b.Property(x => x.PayoutAccountId).HasColumnName("payout_account_id").ValueGeneratedNever();
        b.Property(x => x.ScopeType).HasColumnName("scope_type").HasMaxLength(20).IsRequired();
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.MerchantId).HasColumnName("merchant_id").HasMaxLength(100).IsRequired();
        b.Property(x => x.CredentialCiphertext).HasColumnName("credential_ciphertext").IsRequired();
        b.Property(x => x.CredentialKeyVersion).HasColumnName("credential_key_version").HasMaxLength(50).IsRequired();
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.ReviewStatus).HasColumnName("review_status").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.BankBin).HasColumnName("bank_bin").HasMaxLength(20);
        b.Property(x => x.BankName).HasColumnName("bank_name").HasMaxLength(200);
        b.Property(x => x.AccountNumber).HasColumnName("account_number").HasMaxLength(40);
        b.Property(x => x.AccountHolder).HasColumnName("account_holder").HasMaxLength(200);
        b.Property(x => x.ProviderBankBin).HasColumnName("provider_bank_bin").HasMaxLength(20);
        b.Property(x => x.ProviderAccountNumber).HasColumnName("provider_account_number").HasMaxLength(40);
        b.Property(x => x.ProviderAccountName).HasColumnName("provider_account_name").HasMaxLength(200);
        b.Property(x => x.ProviderCheckedAt).HasColumnName("provider_checked_at");
        b.Property(x => x.SubmittedBy).HasColumnName("submitted_by");
        b.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        b.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        b.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
        b.Property(x => x.ReviewNote).HasColumnName("review_note").HasMaxLength(1000);
        b.Property(x => x.LockedBy).HasColumnName("locked_by");
        b.Property(x => x.LockedAt).HasColumnName("locked_at");
        b.Property(x => x.UnlockedBy).HasColumnName("unlocked_by");
        b.Property(x => x.UnlockedAt).HasColumnName("unlocked_at");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.HasIndex(x => x.ScopeType).IsUnique().HasFilter("status = 'ACTIVE' AND tenant_id IS NULL");
        b.HasIndex(x => x.TenantId).IsUnique().HasFilter("status = 'ACTIVE' AND tenant_id IS NOT NULL");
        // One request waiting for the Super Admin per association.
        b.HasIndex(x => x.TenantId, "IX_PayoutAccount_tenant_id_pending").IsUnique().HasFilter("review_status = 'PENDING'");
        b.HasIndex(x => new { x.ReviewStatus, x.SubmittedAt }, "IX_PayoutAccount_review_queue");
    }
}
