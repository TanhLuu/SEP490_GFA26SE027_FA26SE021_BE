using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("permission", table =>
        {
            table.HasCheckConstraint("ck_permission_status", "status IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(x => x.PermissionId).HasName("pk_permission");
        builder.Property(x => x.PermissionId).HasColumnName("permission_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.Code).HasColumnName("code").HasColumnType("character varying(150)").HasMaxLength(150).IsRequired();
        builder.Property(x => x.Name).HasColumnName("name").HasColumnType("character varying(150)").HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(x => x.ServiceName).HasColumnName("service_name").HasColumnType("character varying(100)").HasMaxLength(100).IsRequired();
        builder.Property(x => x.IsCustomAssignable).HasColumnName("is_custom_assignable").HasColumnType("boolean").IsRequired().HasDefaultValue(true).HasSentinel(true);
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasColumnType("character varying(20)").IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(x => x.Code).HasDatabaseName("ux_permission_code").IsUnique();
    }
}
