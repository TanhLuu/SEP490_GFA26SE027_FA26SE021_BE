using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class PermissionScopeConfiguration : IEntityTypeConfiguration<PermissionScope>
{
    public void Configure(EntityTypeBuilder<PermissionScope> builder)
    {
        builder.ToTable("permission_scope", table =>
        {
            table.HasCheckConstraint("ck_permission_scope_scope_type", "scope_type IN ('PLATFORM', 'TENANT', 'UNIT', 'COMPANY')");
        });
        builder.HasKey(x => new { x.PermissionId, x.ScopeType }).HasName("pk_permission_scope");
        builder.Property(x => x.PermissionId).HasColumnName("permission_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.ScopeType).HasColumnName("scope_type").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.HasOne<Permission>().WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_permission_scope_permission_id");
    }
}
