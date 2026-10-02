using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class AccountRoleAssignmentConfiguration : IEntityTypeConfiguration<AccountRoleAssignment>
{
    public void Configure(EntityTypeBuilder<AccountRoleAssignment> builder)
    {
        builder.ToTable("account_role_assignment", table =>
        {
            table.HasCheckConstraint("ck_account_role_assignment_target_scope_type", "target_scope_type IN ('PLATFORM', 'TENANT', 'UNIT', 'COMPANY')");
            table.HasCheckConstraint("ck_account_role_assignment_status", "status IN ('ACTIVE', 'REVOKED', 'EXPIRED')");
            table.HasCheckConstraint("ck_account_role_assignment_grant_source_type", "grant_source_type IN ('BOOTSTRAP', 'INVITATION', 'MANUAL', 'DOMAIN_EVENT')");
            table.HasCheckConstraint("ck_account_role_assignment_structure_1", "(target_scope_type = 'PLATFORM' AND target_scope_id IS NULL) OR (target_scope_type IN ('TENANT', 'UNIT', 'COMPANY') AND target_scope_id IS NOT NULL)");
        });
        builder.HasKey(x => x.AssignmentId).HasName("pk_account_role_assignment");
        builder.Property(x => x.AssignmentId).HasColumnName("assignment_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.RoleId).HasColumnName("role_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.TargetScopeType).HasColumnName("target_scope_type").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.TargetScopeId).HasColumnName("target_scope_id").HasColumnType("uuid");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.GrantSourceType).HasColumnName("grant_source_type").HasConversion<string>().HasMaxLength(30).HasColumnType("character varying(30)").IsRequired();
        builder.Property(x => x.GrantSourceId).HasColumnName("grant_source_id").HasColumnType("uuid");
        builder.Property(x => x.EffectiveFrom).HasColumnName("effective_from").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.Property(x => x.RevokedByAccountId).HasColumnName("revoked_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.RevokeReason).HasColumnName("revoke_reason").HasColumnType("text");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_account_role_assignment_account_id");
        builder.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_account_role_assignment_role_id");
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.RevokedByAccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_account_role_assignment_revoked_by_account_id");
        builder.HasIndex(x => x.AccountId).HasDatabaseName("ix_account_role_assignment_account_id");
        // Application checks give a useful conflict; this index also protects concurrent/direct persistence writes.
        builder.HasIndex(x => x.AccountId, "ux_account_role_assignment_one_active").IsUnique().HasFilter("status = 'ACTIVE'");
        builder.HasIndex(x => new { x.TargetScopeType, x.TargetScopeId }).HasDatabaseName("ix_account_role_assignment_target_scope_type_target_scope_id");
        builder.HasIndex(x => new { x.AccountId, x.RoleId, x.TargetScopeType, x.TargetScopeId }).HasDatabaseName("ux_account_role_assignment_active").IsUnique().AreNullsDistinct(false).HasFilter("status = 'ACTIVE'");
        builder.HasIndex(x => x.RoleId).HasDatabaseName("ix_account_role_assignment_role_id");
        builder.HasIndex(x => x.RevokedByAccountId).HasDatabaseName("ix_account_role_assignment_revoked_by_account_id");
    }
}
