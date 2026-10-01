using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantSubscriptionConfiguration
    : IEntityTypeConfiguration<TenantSubscription>
{
    public void Configure(EntityTypeBuilder<TenantSubscription> builder)
    {
        builder.ToTable("tenant_subscriptions");
        builder.HasKey(subscription => subscription.SubscriptionId);

        builder.Property(subscription => subscription.SubscriptionId)
            .HasColumnName("subscription_id")
            .ValueGeneratedNever();
        builder.Property(subscription => subscription.TenantId)
            .HasColumnName("tenant_id")
            .IsRequired();
        builder.Property(subscription => subscription.PlanVersionId)
            .HasColumnName("plan_version_id")
            .IsRequired();
        builder.Property(subscription => subscription.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();
        builder.Property(subscription => subscription.StartsAt)
            .HasColumnName("starts_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(subscription => subscription.EndsAt)
            .HasColumnName("ends_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(subscription => subscription.AutoRenew)
            .HasColumnName("auto_renew")
            .IsRequired();
        builder.Property(subscription => subscription.BillingInvoiceId)
            .HasColumnName("billing_invoice_id");
        builder.Property(subscription => subscription.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(subscription => subscription.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(subscription => subscription.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasOne(subscription => subscription.Tenant)
            .WithMany(tenant => tenant.Subscriptions)
            .HasForeignKey(subscription => subscription.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(subscription => subscription.Operation).HasColumnName("operation")
            .HasConversion<string>().HasMaxLength(30).HasDefaultValue(BizConnect.PlatformTenant.Domain.Enums.SubscriptionOperation.INITIAL);
        builder.Property(subscription => subscription.CancelAtPeriodEnd).HasColumnName("cancel_at_period_end").HasDefaultValue(false);
        builder.Property(subscription => subscription.CancellationReason).HasColumnName("cancellation_reason").HasMaxLength(2000);
        builder.Property(subscription => subscription.CancelledAt).HasColumnName("cancelled_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(subscription => subscription.TenantId, "PendingSubscription").IsUnique()
            .HasFilter("status = 'PENDING_PAYMENT'").HasDatabaseName("ux_tenant_subscriptions_pending");
        builder.HasIndex(subscription => subscription.BillingInvoiceId).IsUnique()
            .HasFilter("billing_invoice_id IS NOT NULL").HasDatabaseName("ux_tenant_subscriptions_invoice");
        builder.HasOne(subscription => subscription.PlanVersion)
            .WithMany()
            .HasForeignKey(subscription => subscription.PlanVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(subscription => subscription.TenantId)
            .HasDatabaseName("ix_tenant_subscriptions_tenant_id");
        builder.HasIndex(subscription => new { subscription.TenantId, subscription.Status })
            .HasDatabaseName("ix_tenant_subscriptions_tenant_id_status");
    }
}
