using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class AccountActionTokenConfiguration : IEntityTypeConfiguration<AccountActionToken>
{
    public void Configure(EntityTypeBuilder<AccountActionToken> builder)
    {
        builder.ToTable("account_action_token", table =>
        {
            table.HasCheckConstraint("ck_account_action_token_purpose", "purpose IN ('EMAIL_VERIFICATION', 'PASSWORD_RESET', 'INITIAL_PASSWORD_SETUP', 'EMAIL_CHANGE_CONFIRMATION')");
        });
        builder.HasKey(x => x.TokenId).HasName("pk_account_action_token");
        builder.Property(x => x.TokenId).HasColumnName("token_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.Purpose).HasColumnName("purpose").HasConversion<string>().HasMaxLength(40).HasColumnType("character varying(40)").IsRequired();
        builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasColumnType("bytea").IsRequired();
        builder.Property(x => x.TargetEmail).HasColumnName("target_email").HasColumnType("character varying(320)").HasMaxLength(320);
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.ConsumedAt).HasColumnName("consumed_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.InvalidatedAt).HasColumnName("invalidated_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_account_action_token_account_id");
        builder.HasIndex(x => x.TokenHash).HasDatabaseName("ux_account_action_token_token_hash").IsUnique();
        builder.HasIndex(x => new { x.AccountId, x.Purpose }).HasDatabaseName("ix_account_action_token_account_id_purpose");
    }
}
