using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_token", table =>
        {
            table.HasCheckConstraint("ck_refresh_token_structure_1", "expires_at > issued_at");
        });
        builder.HasKey(x => x.RefreshTokenId).HasName("pk_refresh_token");
        builder.Property(x => x.RefreshTokenId).HasColumnName("refresh_token_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.SessionId).HasColumnName("session_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.ParentTokenId).HasColumnName("parent_token_id").HasColumnType("uuid");
        builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasColumnType("bytea").IsRequired();
        builder.Property(x => x.IssuedAt).HasColumnName("issued_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.ConsumedAt).HasColumnName("consumed_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.ReuseDetectedAt).HasColumnName("reuse_detected_at").HasColumnType("timestamp with time zone");
        builder.HasOne<Session>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_refresh_token_session_id");
        builder.HasOne<RefreshToken>().WithMany().HasForeignKey(x => x.ParentTokenId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_refresh_token_parent_token_id");
        builder.HasIndex(x => x.TokenHash).HasDatabaseName("ux_refresh_token_token_hash").IsUnique();
        builder.HasIndex(x => x.SessionId).HasDatabaseName("ix_refresh_token_session_id");
        builder.HasIndex(x => x.ParentTokenId).HasDatabaseName("ix_refresh_token_parent_token_id");
    }
}
