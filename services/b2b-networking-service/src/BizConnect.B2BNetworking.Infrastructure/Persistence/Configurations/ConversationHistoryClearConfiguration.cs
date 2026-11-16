using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class ConversationHistoryClearConfiguration : IEntityTypeConfiguration<ConversationHistoryClear>
{
    public void Configure(EntityTypeBuilder<ConversationHistoryClear> builder)
    {
        builder.ToTable("ConversationHistoryClear");
        builder.HasKey(x => x.RequestId);
        builder.Property(x => x.ThroughSequence).HasColumnType("bigint");
        builder.HasIndex(x => new { x.AccountId, x.ConversationId, x.ThroughSequence });
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Restrict);
        foreach (var p in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
            if (type == typeof(Guid)) p.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) p.SetColumnType("timestamp with time zone");
        }
    }
}
