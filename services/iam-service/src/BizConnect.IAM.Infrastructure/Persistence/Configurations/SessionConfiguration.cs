using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("session", table =>
        {
            table.HasCheckConstraint("ck_session_structure_1", "idle_expires_at <= absolute_expires_at");
        });
        builder.HasKey(x => x.SessionId).HasName("pk_session");
        builder.Property(x => x.SessionId).HasColumnName("session_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.DeviceId).HasColumnName("device_id").HasColumnType("uuid");
        builder.Property(x => x.IpAddress).HasColumnName("ip_address").HasColumnType("inet");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.LastSeenAt).HasColumnName("last_seen_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.IdleExpiresAt).HasColumnName("idle_expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.AbsoluteExpiresAt).HasColumnName("absolute_expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.MfaVerifiedAt).HasColumnName("mfa_verified_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.RevokedByAccountId).HasColumnName("revoked_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.RevokeReason).HasColumnName("revoke_reason").HasColumnType("character varying(255)").HasMaxLength(255);
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_session_account_id");
        builder.HasOne<Device>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_session_device_id");
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.RevokedByAccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_session_revoked_by_account_id");
        builder.HasIndex(x => new { x.AccountId, x.RevokedAt }).HasDatabaseName("ix_session_account_id_revoked_at");
        builder.HasIndex(x => x.DeviceId).HasDatabaseName("ix_session_device_id");
        builder.HasIndex(x => x.RevokedByAccountId).HasDatabaseName("ix_session_revoked_by_account_id");
    }
}
