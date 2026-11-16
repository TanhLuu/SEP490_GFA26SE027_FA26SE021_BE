using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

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
