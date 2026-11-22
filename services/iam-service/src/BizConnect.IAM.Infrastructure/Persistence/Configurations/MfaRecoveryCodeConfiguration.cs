using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class MfaRecoveryCodeConfiguration : IEntityTypeConfiguration<MfaRecoveryCode>
{
    public void Configure(EntityTypeBuilder<MfaRecoveryCode> builder)
    {
        builder.ToTable("mfa_recovery_code", table =>
        {
        });
        builder.HasKey(x => x.RecoveryCodeId).HasName("pk_mfa_recovery_code");
        builder.Property(x => x.RecoveryCodeId).HasColumnName("recovery_code_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.FactorId).HasColumnName("factor_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.CodeHash).HasColumnName("code_hash").HasColumnType("bytea").IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.UsedAt).HasColumnName("used_at").HasColumnType("timestamp with time zone");
        builder.HasOne<MfaFactor>().WithMany().HasForeignKey(x => x.FactorId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_mfa_recovery_code_factor_id");
        builder.HasIndex(x => x.CodeHash).HasDatabaseName("ux_mfa_recovery_code_code_hash").IsUnique();
        builder.HasIndex(x => new { x.FactorId, x.UsedAt }).HasDatabaseName("ix_mfa_recovery_code_factor_id_used_at");
    }
}
