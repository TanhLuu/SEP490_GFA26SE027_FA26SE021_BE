using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public static class MessagingModel
{
    public static void Configure(ModelBuilder model)
    {
        var conversation = model.Entity<Conversation>();
        conversation.ToTable("Conversation"); conversation.HasKey(x => x.ConversationId);
        conversation.Property(x => x.Status).HasMaxLength(20).IsRequired();
        conversation.HasIndex(x => x.ConnectionId).IsUnique();
        conversation.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
        var message = model.Entity<Message>();
        message.ToTable("Message"); message.HasKey(x => x.MessageId);
        message.Property(x => x.MessageType).HasMaxLength(20).IsRequired();
        message.Property(x => x.Content).HasColumnType("text");
        message.HasIndex(x => new { x.ConversationId, x.SentAt });
        message.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Restrict);
        message.HasOne<Message>().WithMany().HasForeignKey(x => x.ReplyToMessageId).OnDelete(DeleteBehavior.Restrict);
        var attachment = model.Entity<MessageAttachment>();
        attachment.ToTable("MessageAttachment"); attachment.HasKey(x => x.MessageAttachmentId);
        attachment.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        attachment.Property(x => x.ObjectKey).HasMaxLength(500).IsRequired();
        attachment.Property(x => x.ContentType).HasMaxLength(120).IsRequired();
        attachment.Property(x => x.FileSizeBytes).HasColumnType("bigint");
        attachment.Property(x => x.ChecksumSha256).HasMaxLength(64).IsRequired();
        attachment.HasOne<Message>().WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict);
        var receipt = model.Entity<MessageReceipt>();
        receipt.ToTable("MessageReceipt"); receipt.HasKey(x => new { x.MessageId, x.RecipientAccountId });
        receipt.HasOne<Message>().WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict);
        foreach (var entity in new[] { conversation.Metadata, message.Metadata, attachment.Metadata, receipt.Metadata })
            foreach (var p in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                if (type == typeof(Guid)) p.SetColumnType("uuid");
                if (type == typeof(DateTimeOffset)) p.SetColumnType("timestamp with time zone");
            }
    }
}

