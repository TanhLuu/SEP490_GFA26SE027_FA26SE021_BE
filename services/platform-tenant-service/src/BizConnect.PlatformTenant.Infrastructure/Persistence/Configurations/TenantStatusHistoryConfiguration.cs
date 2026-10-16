using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantStatusHistoryConfiguration
    : IEntityTypeConfiguration<TenantStatusHistory>
{
    public void Configure(EntityTypeBuilder<TenantStatusHistory> builder)
    {
        builder.ToTable("tenant_status_history");
        builder.Property(item => item.Reason).HasColumnName("reason").HasMaxLength(500);

        builder.HasKey(history => history.HistoryId);

        builder.Property(history => history.HistoryId)
            .HasColumnName("history_id")
            .ValueGeneratedNever();
        builder.Property(history => history.TenantId)
            .HasColumnName("tenant_id")
            .IsRequired();
        builder.Property(history => history.FromStatus)
            .HasColumnName("from_status")
            .HasConversion<string>()
            .HasMaxLength(30);
        builder.Property(history => history.ToStatus)
            .HasColumnName("to_status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();
        builder.Property(history => history.ChangedByAccountId)
            .HasColumnName("changed_by_account_id");
        builder.Property(history => history.IpAddress)
            .HasColumnName("ip_address")
            .HasMaxLength(45);
        builder.Property(history => history.ChangedAt)
            .HasColumnName("changed_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasOne(history => history.Tenant)
            .WithMany(tenant => tenant.StatusHistory)
            .HasForeignKey(history => history.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(history => new { history.TenantId, history.ChangedAt })
            .HasDatabaseName("ix_tenant_status_history_tenant_id_changed_at");
    }
}
