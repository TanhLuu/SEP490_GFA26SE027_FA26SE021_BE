using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class ProductServiceConfiguration : IEntityTypeConfiguration<ProductService>
{
    public void Configure(EntityTypeBuilder<ProductService> builder)
    {
        builder.ToTable("ProductService", table =>
        {
            table.HasCheckConstraint("CK_ProductService_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
            table.HasCheckConstraint("CK_ProductService_status", "\"status\" IN ('ACTIVE', 'ARCHIVED')");
        });
        builder.HasKey(entity => entity.ProductServiceId);
        builder.Property(entity => entity.ProductServiceId).HasColumnName("product_service_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Name).HasColumnName("name").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(entity => entity.CategoryText).HasColumnName("category_text").HasColumnType("varchar(200)").HasMaxLength(200);
        builder.Property(entity => entity.VisibilityLevel).HasColumnName("visibility_level").HasColumnType("varchar(40)").HasConversion<string>().IsRequired().HasMaxLength(40);
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
