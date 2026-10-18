using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

internal static class BusinessCardModel
{
    public static void Configure(ModelBuilder model)
    {
        var b = model.Entity<BusinessCard>(); b.ToTable("BusinessCard"); b.HasKey(x => x.BusinessCardId);
        b.Property(x => x.DisplayName).HasMaxLength(150).IsRequired(); b.Property(x => x.PositionTitle).HasMaxLength(150);
        b.Property(x => x.QrTokenHash).HasColumnType("bytea").IsRequired(); b.HasIndex(x => x.QrTokenHash).IsUnique();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.IssuedAt).HasColumnType("timestamp with time zone"); b.Property(x => x.ExpiresAt).HasColumnType("timestamp with time zone");
    }
}

