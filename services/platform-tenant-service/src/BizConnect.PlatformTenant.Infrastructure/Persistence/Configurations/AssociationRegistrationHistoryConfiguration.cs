using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class AssociationRegistrationHistoryConfiguration
    : IEntityTypeConfiguration<AssociationRegistrationHistory>
{
    public void Configure(EntityTypeBuilder<AssociationRegistrationHistory> builder)
    {
        builder.ToTable("association_registration_history");
        builder.HasKey(history => history.AssociationRegistrationHistoryId);

        builder.Property(history => history.AssociationRegistrationHistoryId)
            .HasColumnName("association_registration_history_id")
            .ValueGeneratedNever();
        builder.Property(history => history.AssociationRegistrationId)
            .HasColumnName("association_registration_id")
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
        builder.Property(history => history.Reason)
            .HasColumnName("reason");
        builder.Property(history => history.ChangedByAccountId)
            .HasColumnName("changed_by_account_id");
        builder.Property(history => history.ChangedAt)
            .HasColumnName("changed_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasOne(history => history.Registration)
            .WithMany(registration => registration.History)
            .HasForeignKey(history => history.AssociationRegistrationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(history => new { history.AssociationRegistrationId, history.ChangedAt })
            .HasDatabaseName("ix_association_registration_history_registration_changed_at");
    }
}
