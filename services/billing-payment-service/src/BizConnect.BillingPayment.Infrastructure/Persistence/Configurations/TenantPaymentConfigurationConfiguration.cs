using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class TenantPaymentConfigurationConfiguration : IEntityTypeConfiguration<TenantPaymentConfiguration>
{
    public void Configure(EntityTypeBuilder<TenantPaymentConfiguration> builder)
    {
        builder.ToTable("TenantPaymentConfiguration", table =>
        {
            table.HasCheckConstraint("CK_TenantPaymentConfiguration_destination_type", "\"destination_type\" IN ('MERCHANT_ACCOUNT')");
            table.HasCheckConstraint("CK_TenantPaymentConfiguration_verification_method", "\"verification_method\" IN ('WEBHOOK', 'PROVIDER_API')");
            table.HasCheckConstraint("CK_TenantPaymentConfiguration_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(entity => entity.TenantPaymentConfigurationId);
        builder.Property(entity => entity.TenantPaymentConfigurationId).HasColumnName("tenant_payment_configuration_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.PaymentChannelId).HasColumnName("payment_channel_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.DestinationType).HasColumnName("destination_type").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entity => entity.DestinationReference).HasColumnName("destination_reference").HasColumnType("character varying(500)").HasMaxLength(500).IsRequired();
        builder.Property(entity => entity.SecretReference).HasColumnName("secret_reference").HasColumnType("character varying(500)").HasMaxLength(500);
        builder.Property(entity => entity.VerificationMethod).HasColumnName("verification_method").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entity => entity.IsDefault).HasColumnName("is_default").HasColumnType("boolean").IsRequired().HasDefaultValue(false);
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<PaymentChannel>().WithMany().HasForeignKey(entity => entity.PaymentChannelId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.TenantId, entity.PaymentChannelId, entity.Status });
        builder.HasIndex(entity => new { entity.TenantId, entity.PaymentChannelId }).IsUnique().HasFilter("\"is_default\" = TRUE AND \"status\" = 'ACTIVE'");
    }
}