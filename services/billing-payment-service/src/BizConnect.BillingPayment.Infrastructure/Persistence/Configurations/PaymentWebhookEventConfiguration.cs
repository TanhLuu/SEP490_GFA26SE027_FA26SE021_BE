using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Configurations;

public sealed class PaymentWebhookEventConfiguration : IEntityTypeConfiguration<PaymentWebhookEvent>
{
    public void Configure(EntityTypeBuilder<PaymentWebhookEvent> builder)
    {
        builder.ToTable("PaymentWebhookEvent", table =>
        {
            table.HasCheckConstraint("CK_PaymentWebhookEvent_provider_code", "\"provider_code\" IN ('PAYOS')");
            table.HasCheckConstraint("CK_PaymentWebhookEvent_status", "\"status\" IN ('RECEIVED', 'PROCESSED', 'REJECTED', 'FAILED')");
        });
        builder.HasKey(entity => entity.PaymentWebhookEventId);
        builder.Property(entity => entity.PaymentWebhookEventId).HasColumnName("payment_webhook_event_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.ProviderCode).HasColumnName("provider_code").HasColumnType("character varying(50)").HasConversion<string>().HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.ProviderEventId).HasColumnName("provider_event_id").HasColumnType("character varying(180)").HasMaxLength(180).IsRequired();
        builder.Property(entity => entity.EventType).HasColumnName("event_type").HasColumnType("character varying(100)").HasMaxLength(100).IsRequired();
        builder.Property(entity => entity.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        builder.Property(entity => entity.SignatureValid).HasColumnName("signature_valid").HasColumnType("boolean").IsRequired();
        builder.Property(entity => entity.ReceivedAt).HasColumnName("received_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(entity => entity.ProcessedAt).HasColumnName("processed_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("character varying(20)").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasIndex(entity => new { entity.ProviderCode, entity.ProviderEventId }).IsUnique();
    }
}