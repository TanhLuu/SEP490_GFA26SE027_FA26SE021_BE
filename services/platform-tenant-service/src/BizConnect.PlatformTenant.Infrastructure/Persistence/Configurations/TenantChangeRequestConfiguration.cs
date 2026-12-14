using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;
public sealed class TenantChangeRequestConfiguration : IEntityTypeConfiguration<TenantChangeRequest>
{
    /// <summary>At most one open change request per association.</summary>
    public const string OpenRequestIndex = "ux_tenant_change_requests_open";
    public void Configure(EntityTypeBuilder<TenantChangeRequest> b)
    {
        b.ToTable("tenant_change_requests", t => t.HasCheckConstraint("ck_tenant_change_request_status", "status IN ('AWAITING_TENANT', 'SUBMITTED', 'APPROVED', 'REJECTED', 'CANCELLED')"));
        b.HasKey(x => x.RequestId);
        b.Property(x => x.RequestId).HasColumnName("request_id").ValueGeneratedNever();
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(2000).IsRequired();
        b.Property(x => x.ProposedLegalName).HasColumnName("proposed_legal_name").HasMaxLength(255);
        b.Property(x => x.ProposedTaxId).HasColumnName("proposed_tax_id").HasColumnType("varchar(256)").HasMaxLength(256).IsPersonalData(TenantConfiguration.TaxIdPurpose);
        b.Property(x => x.ProposedDisplayName).HasColumnName("proposed_display_name").HasMaxLength(255);
        b.Property(x => x.ProposedShortName).HasColumnName("proposed_short_name").HasMaxLength(100);
        // Proposed contacts are encrypted with the same purposes as the profile's own columns.
        b.Property(x => x.ProposedContactEmail).HasColumnName("proposed_contact_email").HasMaxLength(1024).IsPersonalData("platform.tenant.contact_email");
        b.Property(x => x.ProposedContactPhone).HasColumnName("proposed_contact_phone").HasMaxLength(256).IsPersonalData("platform.tenant.contact_phone");
        b.Property(x => x.ProposedAddressText).HasColumnName("proposed_address_text").HasMaxLength(500);
        b.Property(x => x.RequestedByAccountId).HasColumnName("requested_by_account_id");
        b.Property(x => x.SubmittedAt).HasColumnName("submitted_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.DecidedByAccountId).HasColumnName("decided_by_account_id");
        b.Property(x => x.DecidedAt).HasColumnName("decided_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.DecisionReason).HasColumnName("decision_reason").HasMaxLength(2000);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.TenantId).IsUnique().HasDatabaseName(OpenRequestIndex).HasFilter("status IN ('AWAITING_TENANT', 'SUBMITTED')");
        b.HasIndex(x => new { x.Status, x.UpdatedAt });
    }
}
