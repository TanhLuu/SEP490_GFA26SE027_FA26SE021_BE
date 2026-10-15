using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class PaymentChannelConfiguration : IEntityTypeConfiguration<PaymentChannel>
{
    public void Configure(EntityTypeBuilder<PaymentChannel> builder)
    {
        builder.ToTable("PaymentChannel", table =>
        {
            table.HasCheckConstraint("CK_PaymentChannel_provider_code", "\"provider_code\" IN ('PAYOS')");
            table.HasCheckConstraint("CK_PaymentChannel_channel_type", "\"channel_type\" IN ('ONLINE_GATEWAY')");
            table.HasCheckConstraint("CK_PaymentChannel_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(entity => entity.PaymentChannelId);
        builder.Property(entity => entity.PaymentChannelId).HasColumnName("payment_channel_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.Code).HasColumnName("code").HasColumnType("character varying(80)").HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.ProviderCode).HasColumnName("provider_code").HasColumnType("character varying(50)").HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.ChannelType).HasColumnName("channel_type").HasColumnType("character varying(30)").HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(entity => entity.DisplayName).HasColumnName("display_name").HasColumnType("character varying(150)").HasMaxLength(150).IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasIndex(entity => entity.Code).IsUnique();
    }
}