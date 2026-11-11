using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public static class BusinessNeedModel
{
    public static void Configure(ModelBuilder model)
    {
        var need = model.Entity<BusinessNeed>();
        need.ToTable("BusinessNeed", table => {
            table.HasCheckConstraint("CK_BusinessNeed_TradeNumbers", "(\"Price\" IS NULL OR \"Price\" > 0) AND (\"Quantity\" IS NULL OR \"Quantity\" > 0)");
            table.HasCheckConstraint("CK_BusinessNeed_TradeDates", "\"RequiredFrom\" IS NULL OR \"RequiredUntil\" IS NULL OR \"RequiredFrom\" <= \"RequiredUntil\"");
            table.HasCheckConstraint("CK_BusinessNeed_TradeUnit", "(\"Quantity\" IS NULL AND NOT (\"PriceBasis\" = 'PER_UNIT' AND \"Price\" IS NOT NULL)) OR \"UnitId\" IS NOT NULL");
            table.HasCheckConstraint("CK_BusinessNeed_TradePrice", "\"PriceBasis\" IN ('TOTAL','PER_UNIT') AND (\"Price\" IS NOT NULL OR \"PriceBasis\" = 'TOTAL')");
            table.HasCheckConstraint("CK_BusinessNeed_Expiry", "\"Status\" NOT IN ('ACTIVE','PAUSED') OR \"ExpiresAt\" IS NOT NULL");
            table.HasCheckConstraint("CK_BusinessNeed_Status", "\"Status\" IN ('DRAFT','ACTIVE','PAUSED','CLOSED')");
            // SELL-only is a domain rule: naming the enum column here would suppress its generated enum CHECK.
            table.HasCheckConstraint("CK_BusinessNeed_MinOrder", "\"MinOrderQuantity\" IS NULL OR (\"Quantity\" IS NOT NULL AND \"MinOrderQuantity\" > 0 AND \"MinOrderQuantity\" <= \"Quantity\")");
            table.HasCheckConstraint("CK_BusinessNeed_Pack", "(\"PackContentQuantity\" IS NULL AND \"PackContentUnitId\" IS NULL) OR (\"PackContentQuantity\" IS NOT NULL AND \"PackContentQuantity\" > 0 AND \"PackContentUnitId\" IS NOT NULL AND \"UnitId\" IS NOT NULL AND \"PackContentUnitId\" <> \"UnitId\")");
        });
        need.HasKey(x => x.BusinessNeedId);
        need.Property(x => x.Title).HasMaxLength(250).IsRequired();
        need.Property(x => x.Description).HasColumnType("text").IsRequired();
        need.Property(x => x.NeedType).HasMaxLength(40).IsRequired();
        need.Property(x => x.Status).HasMaxLength(20).IsRequired();
        need.Property(x => x.Version).HasColumnType("bigint").HasDefaultValue(0L).IsConcurrencyToken();
        need.Property(x => x.PublishedAt).HasColumnType("timestamp with time zone");
        need.HasIndex(x => new { x.CompanyId, x.PublishedAt });
        need.HasIndex(x => new { x.Status, x.ExpiresAt });
        need.HasOne(x => x.ProductCategory).WithMany().HasForeignKey(x => x.ProductCategoryId).OnDelete(DeleteBehavior.Restrict);
        need.HasIndex(x => new { x.ProductCategoryId, x.Status });

        need.Property(x => x.PriceBasis).HasMaxLength(20).HasDefaultValue("TOTAL");
        need.Property(x => x.Price).HasPrecision(18, 2);
        need.Property(x => x.Quantity).HasPrecision(15, 3); need.Property(x => x.Location).HasMaxLength(300);
        need.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
        need.Navigation(x => x.Unit).AutoInclude();
        need.Property(x => x.Specification).HasMaxLength(300);
        need.Property(x => x.MinOrderQuantity).HasPrecision(15, 3); need.Property(x => x.PackContentQuantity).HasPrecision(15, 3);
        need.HasOne(x => x.PackContentUnit).WithMany().HasForeignKey(x => x.PackContentUnitId).OnDelete(DeleteBehavior.Restrict);
        need.Navigation(x => x.PackContentUnit).AutoInclude();
        var unit = model.Entity<MeasurementUnit>();
        unit.ToTable("MeasurementUnit", table => table.HasCheckConstraint("CK_MeasurementUnit_Conversion",
            "(\"BaseUnitId\" IS NULL AND \"FactorToBase\" IS NULL) OR (\"BaseUnitId\" IS NOT NULL AND \"FactorToBase\" IS NOT NULL AND \"FactorToBase\" > 0 AND \"BaseUnitId\" <> \"MeasurementUnitId\")"));
        unit.HasKey(x => x.MeasurementUnitId);
        unit.Property(x => x.Code).HasMaxLength(40); unit.Property(x => x.Name).HasMaxLength(100);
        unit.Property(x => x.FactorToBase).HasPrecision(24, 10);
        unit.HasOne(x => x.BaseUnit).WithMany().HasForeignKey(x => x.BaseUnitId).OnDelete(DeleteBehavior.Restrict);
        unit.HasIndex(x => x.Code).IsUnique(); unit.Property(x => x.Version).IsConcurrencyToken();
        var category = model.Entity<ProductCategory>();
        category.ToTable("ProductCategory", table => {
            table.HasCheckConstraint("CK_ProductCategory_Parent", "\"ParentId\" IS NULL OR \"ParentId\" <> \"ProductCategoryId\"");
            table.HasCheckConstraint("CK_ProductCategory_Code", "length(\"Code\") BETWEEN 1 AND 50");
            table.HasCheckConstraint("CK_ProductCategory_Name", "length(trim(\"Name\")) BETWEEN 1 AND 150");
            table.HasCheckConstraint("CK_ProductCategory_SortOrder", "(\"ParentId\" IS NULL AND \"SortOrder\" IS NOT NULL AND \"SortOrder\" >= 0) OR (\"ParentId\" IS NOT NULL AND \"SortOrder\" IS NULL)");
        });
        category.HasKey(x => x.ProductCategoryId);
        category.Property(x => x.Code).HasMaxLength(50).IsRequired();
        category.Property(x => x.Name).HasMaxLength(150).IsRequired();
        category.HasOne(x => x.Parent).WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        category.HasIndex(x => x.Code).IsUnique();
        category.HasIndex(x => new { x.ParentId, x.Name }).IsUnique().AreNullsDistinct(false);
        category.Property(x => x.Version).IsConcurrencyToken();
        var scope = model.Entity<BusinessNeedScope>();
        scope.ToTable("BusinessNeedScope");
        scope.HasKey(x => new { x.BusinessNeedId, x.TenantId });
        need.HasMany(x => x.Scopes).WithOne().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Restrict);
        foreach (var entity in new[] { need.Metadata, scope.Metadata, unit.Metadata, category.Metadata })
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type == typeof(Guid)) property.SetColumnType("uuid");
                if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            }
    }
}
