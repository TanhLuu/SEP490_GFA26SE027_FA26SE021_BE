using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        builder.ToTable("ProductCategory", table => {
            table.HasCheckConstraint("CK_ProductCategory_Parent", "\"ParentId\" IS NULL OR \"ParentId\" <> \"ProductCategoryId\"");
            table.HasCheckConstraint("CK_ProductCategory_Code", "length(\"Code\") BETWEEN 1 AND 50");
            table.HasCheckConstraint("CK_ProductCategory_Name", "length(trim(\"Name\")) BETWEEN 1 AND 150");
            table.HasCheckConstraint("CK_ProductCategory_SortOrder", "(\"ParentId\" IS NULL AND \"SortOrder\" IS NOT NULL AND \"SortOrder\" >= 0) OR (\"ParentId\" IS NOT NULL AND \"SortOrder\" IS NULL)");
        });
        builder.HasKey(x => x.ProductCategoryId);
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.HasOne(x => x.Parent).WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => new { x.ParentId, x.Name }).IsUnique().AreNullsDistinct(false);
        builder.Property(x => x.Version).IsConcurrencyToken();
        foreach (var property in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid)) property.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
        }
    }
}
