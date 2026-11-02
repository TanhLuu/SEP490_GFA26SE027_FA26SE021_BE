using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;
public sealed class MerchantCredentialConfiguration : IEntityTypeConfiguration<MerchantCredential>
{
    public void Configure(EntityTypeBuilder<MerchantCredential> b)
    {
        b.ToTable("MerchantCredential", t =>
        {
            t.HasCheckConstraint("CK_MerchantCredential_scope", "(scope_type = 'PLATFORM' AND scope_id = '00000000-0000-0000-0000-000000000000' AND tenant_payment_configuration_id IS NULL) OR (scope_type = 'TENANT' AND scope_id <> '00000000-0000-0000-0000-000000000000' AND tenant_payment_configuration_id IS NOT NULL)");
            t.HasCheckConstraint("CK_MerchantCredential_provider", "provider_code IN ('PAYOS')");
            t.HasCheckConstraint("CK_MerchantCredential_ciphertext", "octet_length(credential_ciphertext) >= 30");
        });
        b.HasKey(x => x.MerchantCredentialId);
        b.Property(x => x.MerchantCredentialId).HasColumnName("merchant_credential_id").ValueGeneratedNever();
        b.Property(x => x.ScopeType).HasColumnName("scope_type").HasMaxLength(20).IsRequired();
        b.Property(x => x.ScopeId).HasColumnName("scope_id");
        b.Property(x => x.PaymentChannelId).HasColumnName("payment_channel_id");
        b.Property(x => x.ProviderCode).HasColumnName("provider_code").HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.TenantPaymentConfigurationId).HasColumnName("tenant_payment_configuration_id");
        b.Property(x => x.MerchantId).HasColumnName("merchant_id").HasMaxLength(100).IsRequired();
        b.Property(x => x.CredentialCiphertext).HasColumnName("credential_ciphertext").IsRequired();
        b.Property(x => x.CredentialKeyVersion).HasColumnName("credential_key_version").HasMaxLength(50).IsRequired();
        b.Property(x => x.IsCurrent).HasColumnName("is_current");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasOne<PaymentChannel>().WithMany().HasForeignKey(x => x.PaymentChannelId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TenantPaymentConfiguration>().WithMany().HasForeignKey(x => x.TenantPaymentConfigurationId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ScopeType, x.ScopeId, x.PaymentChannelId }).IsUnique().HasFilter("is_current = TRUE");
    }
}
