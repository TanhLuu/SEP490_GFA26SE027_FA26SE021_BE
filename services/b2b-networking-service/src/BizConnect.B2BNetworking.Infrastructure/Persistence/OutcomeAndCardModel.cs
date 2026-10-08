using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

internal static class OutcomeAndCardModel
{
    public static void Configure(ModelBuilder model)
    {
        var o = model.Entity<ConnectionOutcome>(); o.ToTable("ConnectionOutcome"); o.HasKey(x => x.ConnectionOutcomeId);
        o.Property(x => x.OutcomeType).HasMaxLength(40).IsRequired(); o.Property(x => x.Summary).HasColumnType("text");
        o.Property(x => x.ReportedAt).HasColumnType("timestamp with time zone");
        o.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
        var c = model.Entity<OutcomeConfirmation>(); c.ToTable("OutcomeConfirmation"); c.HasKey(x => x.OutcomeConfirmationId);
        c.Property(x => x.Status).HasMaxLength(20).IsRequired(); c.Property(x => x.Comment).HasColumnType("text");
        c.Property(x => x.ConfirmedAt).HasColumnType("timestamp with time zone");
        c.HasIndex(x => new { x.ConnectionOutcomeId, x.CompanyId }).IsUnique();
        c.HasOne<ConnectionOutcome>().WithMany().HasForeignKey(x => x.ConnectionOutcomeId).OnDelete(DeleteBehavior.Restrict);
        var b = model.Entity<BusinessCard>(); b.ToTable("BusinessCard"); b.HasKey(x => x.BusinessCardId);
        b.Property(x => x.DisplayName).HasMaxLength(150).IsRequired(); b.Property(x => x.PositionTitle).HasMaxLength(150);
        b.Property(x => x.QrTokenHash).HasColumnType("bytea").IsRequired(); b.HasIndex(x => x.QrTokenHash).IsUnique();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.IssuedAt).HasColumnType("timestamp with time zone"); b.Property(x => x.ExpiresAt).HasColumnType("timestamp with time zone");
    }
}

