using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public static class NetworkingModel
{
    public static void Configure(ModelBuilder model)
    {
        var intro = model.Entity<BusinessIntroduction>();
        intro.ToTable("BusinessIntroduction"); intro.HasKey(x => x.IntroductionId);
        intro.Property(x => x.IntroducerType).HasMaxLength(30).IsRequired();
        intro.Property(x => x.Status).HasMaxLength(20).IsRequired();
        intro.Property(x => x.Message).HasColumnType("text");
        intro.HasOne<BusinessNeed>().WithMany().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Restrict);
        intro.HasOne<TradeOpportunity>().WithMany().HasForeignKey(x => x.TradeOpportunityId).OnDelete(DeleteBehavior.Restrict);
        var connection = model.Entity<Connection>();
        connection.ToTable("Connection"); connection.HasKey(x => x.ConnectionId);
        connection.Ignore(x => x.Pair);
        connection.Property(x => x.Status).HasMaxLength(20).IsRequired();
        connection.Property(x => x.Version).HasColumnType("bigint").HasDefaultValue(0L).IsConcurrencyToken();
        connection.HasIndex(x => new { x.CompanyAId, x.CompanyBId }).IsUnique();
        connection.HasIndex(x => x.Status);
        var context = model.Entity<ConnectionContext>();
        context.ToTable("ConnectionContext"); context.HasKey(x => x.ConnectionContextId);
        context.Property(x => x.SourceType).HasMaxLength(30).IsRequired();
        context.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
        var history = model.Entity<ConnectionHistory>();
        history.ToTable("ConnectionHistory"); history.HasKey(x => x.ConnectionHistoryId);
        history.Property(x => x.FromStatus).HasMaxLength(20);
        history.Property(x => x.ToStatus).HasMaxLength(20).IsRequired();
        history.Property(x => x.Reason).HasColumnType("text");
        history.HasIndex(x => new { x.ConnectionId, x.OccurredAt });
        history.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
        foreach (var entity in new[] { intro.Metadata, connection.Metadata, context.Metadata, history.Metadata })
            foreach (var property in entity.GetProperties())
            {
                var scalar = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (scalar == typeof(Guid)) property.SetColumnType("uuid");
                if (scalar == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            }
    }
}

