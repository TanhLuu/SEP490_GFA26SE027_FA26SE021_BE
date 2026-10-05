using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("role", table =>
        {
            table.HasCheckConstraint("ck_role_role_type", "role_type IN ('SYSTEM', 'CUSTOM')");
            table.HasCheckConstraint("ck_role_owner_scope_type", "owner_scope_type IN ('PLATFORM', 'TENANT', 'COMPANY')");
            table.HasCheckConstraint("ck_role_status", "status IN ('ACTIVE', 'INACTIVE')");
            table.HasCheckConstraint("ck_role_structure_1", "(role_type = 'SYSTEM' AND owner_scope_type = 'PLATFORM' AND owner_scope_id IS NULL) OR (role_type = 'CUSTOM' AND owner_scope_type = 'TENANT' AND owner_scope_id IS NOT NULL)");
        });
        builder.HasKey(x => x.RoleId).HasName("pk_role");
        builder.Property(x => x.RoleId).HasColumnName("role_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("code").HasColumnType("character varying(100)").HasMaxLength(100).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasColumnType("character varying(150)").HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(x => x.RoleType).HasColumnName("role_type").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.OwnerScopeType).HasColumnName("owner_scope_type").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.OwnerScopeId).HasColumnName("owner_scope_id").HasColumnType("uuid");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.CreatedByAccountId).HasColumnName("created_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.CreatedByAccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_role_created_by_account_id");
        builder.HasIndex(x => new { x.Code, x.OwnerScopeType, x.OwnerScopeId }).HasDatabaseName("ux_role_code_owner_scope_type_owner_scope_id").IsUnique().AreNullsDistinct(false);
        builder.HasIndex(x => x.CreatedByAccountId).HasDatabaseName("ix_role_created_by_account_id");
    }
}
