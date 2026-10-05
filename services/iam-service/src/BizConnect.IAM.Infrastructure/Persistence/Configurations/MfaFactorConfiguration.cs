using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class MfaFactorConfiguration : IEntityTypeConfiguration<MfaFactor>
{
    public void Configure(EntityTypeBuilder<MfaFactor> builder)
    {
        builder.ToTable("mfa_factor", table =>
        {
            table.HasCheckConstraint("ck_mfa_factor_factor_type", "factor_type IN ('TOTP')");
            table.HasCheckConstraint("ck_mfa_factor_status", "status IN ('PENDING', 'ACTIVE', 'REVOKED')");
        });
        builder.HasKey(x => x.FactorId).HasName("pk_mfa_factor");
        builder.Property(x => x.FactorId).HasColumnName("factor_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.FactorType).HasColumnName("factor_type").HasConversion<string>().HasMaxLength(30).HasColumnType("character varying(30)").IsRequired();
        builder.Property(x => x.SecretCiphertext).HasColumnName("secret_ciphertext").HasColumnType("bytea").IsRequired();
        builder.Property(x => x.EncryptionKeyVersion).HasColumnName("encryption_key_version").HasColumnType("character varying(50)").HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.VerifiedAt).HasColumnName("verified_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.LastUsedAt).HasColumnName("last_used_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_mfa_factor_account_id");
        builder.HasIndex(x => new { x.AccountId, x.Status }).HasDatabaseName("ix_mfa_factor_account_id_status");
    }
}
