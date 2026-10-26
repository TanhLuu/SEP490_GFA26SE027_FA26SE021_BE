using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class SupportRequestConfiguration : IEntityTypeConfiguration<SupportRequest>
{
    public void Configure(EntityTypeBuilder<SupportRequest> builder)
    {
        builder.ToTable("support_requests", table =>
        {
            table.HasCheckConstraint("ck_support_requests_requester",
                "((tenant_id IS NULL) <> (requester_company_id IS NULL)) AND (recipient_tenant_id IS NULL OR requester_company_id IS NOT NULL)");
            string Codes(SupportChannel channel) => string.Join(",", Enum.GetValues<SupportCategory>()
                .Where(category => SupportRouting.Allows(category, channel)).Select(category => "'" + category + "'"));
            table.HasCheckConstraint("ck_support_requests_category_route",
                $"(tenant_id IS NOT NULL AND category IN ({Codes(SupportChannel.AA_TO_SA)})) OR " +
                $"(requester_company_id IS NOT NULL AND recipient_tenant_id IS NULL AND category IN ({Codes(SupportChannel.BUSINESS_TO_SA)})) OR " +
                $"(requester_company_id IS NOT NULL AND recipient_tenant_id IS NOT NULL AND category IN ({Codes(SupportChannel.BUSINESS_TO_AA)}))");
        });
        builder.HasKey(item => item.SupportRequestId);
        builder.Property(item => item.SupportRequestId).HasColumnName("support_request_id").ValueGeneratedNever();
        builder.Property(item => item.TenantId).HasColumnName("tenant_id");
        builder.Property(item => item.RequesterCompanyId).HasColumnName("requester_company_id");
        builder.Property(item => item.RecipientTenantId).HasColumnName("recipient_tenant_id");
        builder.HasOne(item => item.RecipientTenant).WithMany().HasForeignKey(item => item.RecipientTenantId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.RecipientTenantId, item.CreatedAt });
        builder.Property(item => item.RequesterAccountId).HasColumnName("requester_account_id");
        builder.Property(item => item.Category).HasColumnName("category").HasConversion<string>().HasMaxLength(80).IsRequired();
        builder.Property(item => item.RelatedObjectId).HasColumnName("related_object_id");
        builder.Property(item => item.SourceScreen).HasColumnName("source_screen").HasMaxLength(200);
        builder.Property(item => item.OccurredAt).HasColumnName("occurred_at");
        builder.Property(item => item.Subject).HasColumnName("subject").HasMaxLength(200).IsRequired();
        builder.Property(item => item.Description).HasColumnName("description").IsRequired();
        builder.Property(item => item.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.Property(item => item.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.Property(item => item.ResolvedAt).HasColumnName("resolved_at").HasColumnType("timestamp with time zone");
        builder.Property(item => item.ResolutionText).HasColumnName("resolution_text").HasMaxLength(8000);
        builder.Property(item => item.AutoCloseAt).HasColumnName("auto_close_at");
        builder.Property(item => item.ReminderSentAt).HasColumnName("reminder_sent_at");
        builder.Property(item => item.ClosedAt).HasColumnName("closed_at");
        builder.Property(item => item.ClosedByAccountId).HasColumnName("closed_by_account_id");
        builder.Property(item => item.ClosureReason).HasColumnName("closure_reason").HasMaxLength(30);
        builder.Property(item => item.Version).HasColumnName("version").HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasIndex(item => new {item.Status,item.AutoCloseAt});
        builder.HasOne(item => item.Tenant).WithMany().HasForeignKey(item => item.TenantId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(item => new { item.RequesterCompanyId, item.CreatedAt }).HasDatabaseName("ix_support_requests_company_created_at");
        builder.HasIndex(item => new { item.TenantId, item.Status, item.CreatedAt })
            .HasDatabaseName("ix_support_requests_tenant_status_created_at");
        builder.HasIndex(item => new { item.Status, item.CreatedAt })
            .HasDatabaseName("ix_support_requests_status_created_at");
    }
}
