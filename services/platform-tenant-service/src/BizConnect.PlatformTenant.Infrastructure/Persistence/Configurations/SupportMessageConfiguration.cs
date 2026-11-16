using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class SupportMessageConfiguration : IEntityTypeConfiguration<SupportMessage>
{
    public void Configure(EntityTypeBuilder<SupportMessage> b)
    {
        b.ToTable("support_messages", t =>
        {
            t.HasCheckConstraint("ck_support_message_role", "author_role IN ('AA','SA','BUSINESS','SYSTEM')");
            t.HasCheckConstraint("ck_support_message_body", "char_length(body) BETWEEN 1 AND 8000");
        });
        b.HasKey(x => x.MessageId);
        b.Property(x => x.MessageId).HasColumnName("message_id").ValueGeneratedNever();
        b.Property(x => x.SupportRequestId).HasColumnName("support_request_id");
        b.Property(x => x.AuthorAccountId).HasColumnName("author_account_id");
        b.Property(x => x.AuthorRole).HasConversion<string>().HasColumnName("author_role").HasMaxLength(10);
        b.Property(x => x.Kind).HasConversion<string>().HasColumnName("kind").HasMaxLength(30);
        b.Property(x => x.Body).HasColumnName("body").HasMaxLength(8000);
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.ClientRequestId).HasColumnName("client_request_id");
        b.Property(x => x.InputHash).HasColumnName("input_hash").HasMaxLength(64);
        b.HasOne<SupportRequest>().WithMany().HasForeignKey(x => x.SupportRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.SupportRequestId, x.CreatedAt, x.MessageId });
        b.HasIndex(x => new { x.SupportRequestId, x.AuthorAccountId, x.ClientRequestId }).IsUnique().HasFilter("client_request_id IS NOT NULL");
    }
}
