using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class AccountSecurityStateConfiguration : IEntityTypeConfiguration<AccountSecurityState>
{
    public void Configure(EntityTypeBuilder<AccountSecurityState> builder)
    {
        builder.ToTable("account_security_state", table =>
        {
            table.HasCheckConstraint("ck_account_security_state_structure_1", "failed_login_count >= 0");
        });
        builder.HasKey(x => x.AccountId).HasName("pk_account_security_state");
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.FailedLoginCount).HasColumnName("failed_login_count").HasColumnType("integer").IsRequired().HasDefaultValue(0);
        builder.Property(x => x.LockedUntil).HasColumnName("locked_until").HasColumnType("timestamp with time zone");
        builder.Property(x => x.LastSuccessfulLoginAt).HasColumnName("last_successful_login_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.LastFailedLoginAt).HasColumnName("last_failed_login_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.LastMfaFailureAt).HasColumnName("last_mfa_failure_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.SecurityStamp).HasColumnName("security_stamp").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<Account>().WithOne().HasForeignKey<AccountSecurityState>(x => x.AccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_account_security_state_account_id");
    }
}
