using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class MessageAttachmentConfiguration : IEntityTypeConfiguration<MessageAttachment>
{
    public void Configure(EntityTypeBuilder<MessageAttachment> builder)
    {
        builder.ToTable("MessageAttachment");
        builder.HasKey(x => x.MessageAttachmentId);
        builder.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ObjectKey).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        builder.Property(x => x.FileSizeBytes).HasColumnType("bigint");
        builder.Property(x => x.ChecksumSha256).HasMaxLength(64).IsRequired();
        builder.HasOne<Message>().WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict);
        foreach (var p in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
            if (type == typeof(Guid)) p.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) p.SetColumnType("timestamp with time zone");
        }
    }
}
