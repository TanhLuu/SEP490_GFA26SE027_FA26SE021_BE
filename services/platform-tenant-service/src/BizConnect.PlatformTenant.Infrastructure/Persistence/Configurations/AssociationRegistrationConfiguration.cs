using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class AssociationRegistrationConfiguration
    : IEntityTypeConfiguration<AssociationRegistration>
{
    public void Configure(EntityTypeBuilder<AssociationRegistration> builder)
    {
        builder.ToTable("association_registrations");
        builder.HasKey(registration => registration.AssociationRegistrationId);

        builder.Property(registration => registration.AssociationRegistrationId)
            .HasColumnName("association_registration_id")
            .ValueGeneratedNever();
        builder.Property(registration => registration.SubmittedByAccountId)
            .HasColumnName("submitted_by_account_id")
            .IsRequired();
        builder.Property(registration => registration.LegalName)
            .HasColumnName("legal_name")
            .HasMaxLength(255)
            .IsRequired();
        builder.Property(registration => registration.ShortName)
            .HasColumnName("short_name")
            .HasMaxLength(100);
        builder.Property(registration => registration.ContactEmail)
            .HasColumnName("contact_email")
            .HasMaxLength(320)
            .IsRequired();
        builder.Property(registration => registration.ContactPhone)
            .HasColumnName("contact_phone")
            .HasMaxLength(30);
        builder.Property(registration => registration.AddressText)
            .HasColumnName("address_text");
        builder.Property(registration => registration.RepresentativeName)
            .HasColumnName("representative_name")
            .HasMaxLength(150)
            .IsRequired();
        builder.Property(registration => registration.RepresentativeEmail)
            .HasColumnName("representative_email")
            .HasMaxLength(320)
            .IsRequired();
        builder.Property(registration => registration.RequestedPlanVersionId)
            .HasColumnName("requested_plan_version_id");
        builder.Property(registration => registration.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();
        builder.Property(registration => registration.ApprovedTenantId)
            .HasColumnName("approved_tenant_id");
        builder.Property(registration => registration.SubmittedAt)
            .HasColumnName("submitted_at")
            .HasColumnType("timestamp with time zone");
        builder.Property(registration => registration.ReviewedAt)
            .HasColumnName("reviewed_at")
            .HasColumnType("timestamp with time zone");
        builder.Property(registration => registration.ReviewedByAccountId)
            .HasColumnName("reviewed_by_account_id");
        builder.Property(registration => registration.RejectionReason)
            .HasColumnName("rejection_reason");
        builder.Property(registration => registration.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(registration => registration.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();
        builder.Property(registration => registration.Version)
            .HasColumnName("version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasOne(registration => registration.RequestedPlanVersion)
            .WithMany()
            .HasForeignKey(registration => registration.RequestedPlanVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>()
            .WithOne()
            .HasForeignKey<AssociationRegistration>(registration => registration.ApprovedTenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(registration => registration.SubmittedByAccountId)
            .HasDatabaseName("ix_association_registrations_submitted_by_account_id");
        builder.HasIndex(registration => registration.ApprovedTenantId)
            .IsUnique()
            .HasFilter("approved_tenant_id IS NOT NULL")
            .HasDatabaseName("ux_association_registrations_approved_tenant_id");
        builder.HasIndex(registration => new { registration.Status, registration.SubmittedAt })
            .HasDatabaseName("ix_association_registrations_status_submitted_at");
    }
}
