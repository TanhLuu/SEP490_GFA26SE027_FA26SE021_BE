using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("Message");
        builder.HasKey(x => x.MessageId);
        builder.Property(x => x.Sequence).UseIdentityAlwaysColumn();
        builder.HasIndex(x => new { x.ConversationId, x.Sequence });
        builder.Property(x => x.MessageType).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Content).HasColumnType("text");
        builder.HasIndex(x => new { x.ConversationId, x.SentAt });
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Restrict);
        foreach (var p in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
            if (type == typeof(Guid)) p.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) p.SetColumnType("timestamp with time zone");
        }
    }
}
