using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class MessageReceiptConfiguration : IEntityTypeConfiguration<MessageReceipt>
{
    public void Configure(EntityTypeBuilder<MessageReceipt> builder)
    {
        builder.ToTable("MessageReceipt");
        builder.HasKey(x => new { x.MessageId, x.RecipientAccountId });
        builder.HasOne<Message>().WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict);
        foreach (var p in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
            if (type == typeof(Guid)) p.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) p.SetColumnType("timestamp with time zone");
        }
    }
}
