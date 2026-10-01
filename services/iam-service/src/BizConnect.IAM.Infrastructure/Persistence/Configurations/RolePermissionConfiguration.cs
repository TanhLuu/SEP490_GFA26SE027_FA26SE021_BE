using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permission", table =>
        {
        });
        builder.HasKey(x => new { x.RoleId, x.PermissionId }).HasName("pk_role_permission");
        builder.Property(x => x.RoleId).HasColumnName("role_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.PermissionId).HasColumnName("permission_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.GrantedByAccountId).HasColumnName("granted_by_account_id").HasColumnType("uuid");
        builder.Property(x => x.GrantedAt).HasColumnName("granted_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_role_permission_role_id");
        builder.HasOne<Permission>().WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_role_permission_permission_id");
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.GrantedByAccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_role_permission_granted_by_account_id");
        builder.HasIndex(x => x.PermissionId).HasDatabaseName("ix_role_permission_permission_id");
        builder.HasIndex(x => x.GrantedByAccountId).HasDatabaseName("ix_role_permission_granted_by_account_id");
    }
}
