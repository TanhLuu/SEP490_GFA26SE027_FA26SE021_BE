using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class ContentCategoryConfiguration : IEntityTypeConfiguration<ContentCategory>
{
    public void Configure(EntityTypeBuilder<ContentCategory> builder)
    {
        builder.ToTable("content_categories", table =>
        {
            table.HasCheckConstraint("ck_content_categories_status", "status IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(x => x.CategoryId);
        builder.Property(x => x.CategoryId).ValueGeneratedNever();
        builder.Property(x => x.CategoryId).HasColumnName("category_id").HasColumnType("uuid");
        builder.Property(x => x.TenantId).HasColumnName("tenant_id").HasColumnType("uuid");
        builder.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(x => new { x.TenantId, x.Name }).IsUnique().HasDatabaseName("ux_content_categories_tenant_name");
    }
}
