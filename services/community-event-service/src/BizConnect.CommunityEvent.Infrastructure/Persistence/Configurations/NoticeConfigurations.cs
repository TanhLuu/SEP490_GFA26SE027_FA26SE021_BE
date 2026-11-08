using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;
public sealed class AssociationNoticeConfiguration : IEntityTypeConfiguration<AssociationNotice>
{
    public void Configure(EntityTypeBuilder<AssociationNotice> builder)
    {
        builder.ToTable("association_notices", table =>
        {
            table.HasCheckConstraint("ck_association_notices_priority", "priority IN ('NORMAL', 'IMPORTANT')");
            table.HasCheckConstraint("ck_association_notices_status", "status IN ('SENDING', 'SENT')");
            // One audience only: package lists and expiry windows never mix, so a notice cannot silently broaden.
            table.HasCheckConstraint("ck_association_notices_audience",
                "(audience_type = 'ALL_MEMBERS' AND cardinality(package_ids) = 0 AND expiring_within_days IS NULL) OR " +
                "(audience_type = 'MEMBERSHIP_PACKAGE' AND cardinality(package_ids) BETWEEN 1 AND 50 AND expiring_within_days IS NULL) OR " +
                "(audience_type = 'EXPIRING_MEMBERS' AND cardinality(package_ids) = 0 AND expiring_within_days IS NOT NULL AND expiring_within_days BETWEEN 1 AND 90)");
            table.HasCheckConstraint("ck_association_notices_counts", "recipient_count >= 0 AND reminder_count BETWEEN 0 AND 3");
        });
        builder.HasKey(x => x.NoticeId);
        builder.Property(x => x.NoticeId).HasColumnName("notice_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").HasColumnType("uuid");
        builder.Property(x => x.Title).HasColumnName("title").HasMaxLength(150).IsRequired();
        builder.Property(x => x.Body).HasColumnName("body").HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Priority).HasConversion<string>().HasColumnName("priority").HasMaxLength(20).IsRequired();
        builder.Property(x => x.AudienceType).HasConversion<string>().HasColumnName("audience_type").HasMaxLength(30).IsRequired();
        builder.Property(x => x.PackageIds).HasColumnName("package_ids").HasColumnType("uuid[]").IsRequired();
        builder.Property(x => x.ExpiringWithinDays).HasColumnName("expiring_within_days");
        builder.Property(x => x.Status).HasConversion<string>().HasColumnName("status").HasMaxLength(20).IsRequired();
        builder.Property(x => x.RecipientCount).HasColumnName("recipient_count");
        builder.Property(x => x.ReminderCount).HasColumnName("reminder_count");
        builder.Property(x => x.LastRemindedAt).HasColumnName("last_reminded_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CreatedByAccountId).HasColumnName("created_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.SentAt).HasColumnName("sent_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.Version).HasColumnName("version").HasColumnType("bigint").IsConcurrencyToken();
        builder.HasIndex(x => new { x.TenantId, x.CreatedAt }).HasDatabaseName("ix_association_notices_tenant_created_at");
    }
}

public sealed class NoticeRecipientConfiguration : IEntityTypeConfiguration<NoticeRecipient>
{
    public void Configure(EntityTypeBuilder<NoticeRecipient> builder)
    {
        builder.ToTable("association_notice_recipients");
        builder.HasKey(x => new { x.NoticeId, x.AccountId });
        builder.Property(x => x.NoticeId).HasColumnName("notice_id").HasColumnType("uuid");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").HasColumnType("uuid");
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid");
        builder.Property(x => x.CompanyId).HasColumnName("company_id").HasColumnType("uuid");
        builder.Property(x => x.DeliveredAt).HasColumnName("delivered_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ReadAt).HasColumnName("read_at").HasColumnType("timestamp with time zone");
        builder.HasOne<AssociationNotice>().WithMany().HasForeignKey(x => x.NoticeId).OnDelete(DeleteBehavior.Cascade);
        // A member's own list, and the unread list of one notice.
        builder.HasIndex(x => new { x.TenantId, x.AccountId, x.DeliveredAt }).HasDatabaseName("ix_association_notice_recipients_member");
        builder.HasIndex(x => new { x.NoticeId, x.ReadAt }).HasDatabaseName("ix_association_notice_recipients_unread");
    }
}
