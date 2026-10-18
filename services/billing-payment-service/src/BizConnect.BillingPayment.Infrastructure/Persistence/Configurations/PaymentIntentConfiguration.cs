using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class PaymentIntentConfiguration : IEntityTypeConfiguration<PaymentIntent>
{
    public void Configure(EntityTypeBuilder<PaymentIntent> builder)
    {
        builder.ToTable("PaymentIntent", table =>
        {
            table.HasCheckConstraint("CK_PaymentIntent_status", "\"status\" IN ('CREATED', 'PENDING', 'SUCCEEDED', 'FAILED', 'CANCELLED', 'EXPIRED')");
            table.HasCheckConstraint("CK_PaymentIntent_requested_amount", "\"requested_amount\" > 0");
        });
        builder.HasKey(entity => entity.PaymentIntentId);
        builder.Property(entity => entity.PaymentIntentId).HasColumnName("payment_intent_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.InvoiceId).HasColumnName("invoice_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.PaymentChannelId).HasColumnName("payment_channel_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.TenantPaymentConfigurationId).HasColumnName("tenant_payment_configuration_id").HasColumnType("uuid");
        builder.Property(entity => entity.MerchantCredentialId).HasColumnName("merchant_credential_id").HasColumnType("uuid");
        builder.Property(entity => entity.DestinationReferenceSnapshot).HasColumnName("destination_reference_snapshot").HasColumnType("character varying(500)").HasMaxLength(500);
        builder.Property(entity => entity.ClientRequestId).HasColumnName("client_request_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.RequestedAmount).HasColumnName("requested_amount").HasColumnType("numeric(18,2)").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.ProviderReference).HasColumnName("provider_reference").HasColumnType("character varying(150)").HasMaxLength(150);
        builder.Property(entity => entity.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.CheckoutUrl).HasColumnName("checkout_url").HasMaxLength(2000);
        builder.Property(entity => entity.ProviderDetails).HasColumnName("provider_details").HasColumnType("jsonb");
        builder.Property(entity => entity.ProviderSyncedAt).HasColumnName("provider_synced_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.ProviderStatus).HasColumnName("provider_status").HasMaxLength(30);
        builder.Property(entity => entity.ProviderAmountPaid).HasColumnName("provider_amount_paid").HasColumnType("numeric(18,2)");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<Invoice>().WithMany().HasForeignKey(entity => entity.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PaymentChannel>().WithMany().HasForeignKey(entity => entity.PaymentChannelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TenantPaymentConfiguration>().WithMany().HasForeignKey(entity => entity.TenantPaymentConfigurationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MerchantCredential>().WithMany().HasForeignKey(entity => entity.MerchantCredentialId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.ClientRequestId).IsUnique();
        builder.HasIndex(entity => entity.ProviderReference).IsUnique().HasFilter("\"provider_reference\" IS NOT NULL");
    }
}
