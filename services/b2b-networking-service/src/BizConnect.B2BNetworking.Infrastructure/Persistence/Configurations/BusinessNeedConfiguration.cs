using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class BusinessNeedConfiguration : IEntityTypeConfiguration<BusinessNeed>
{
    public void Configure(EntityTypeBuilder<BusinessNeed> builder)
    {
        builder.ToTable("BusinessNeed", table => {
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
        builder.HasKey(x => x.BusinessNeedId);
        builder.Property(x => x.Title).HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasColumnType("text").IsRequired();
        builder.Property(x => x.NeedType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Version).HasColumnType("bigint").HasDefaultValue(0L).IsConcurrencyToken();
        builder.Property(x => x.PublishedAt).HasColumnType("timestamp with time zone");
        builder.HasIndex(x => new { x.CompanyId, x.PublishedAt });
        builder.HasIndex(x => new { x.Status, x.ExpiresAt });
        builder.HasOne(x => x.ProductCategory).WithMany().HasForeignKey(x => x.ProductCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ProductCategoryId, x.Status });
        builder.Property(x => x.PriceBasis).HasMaxLength(20).HasDefaultValue("TOTAL");
        builder.Property(x => x.Price).HasPrecision(18, 2);
        builder.Property(x => x.Quantity).HasPrecision(15, 3);
        builder.Property(x => x.Location).HasMaxLength(300);
        builder.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Unit).AutoInclude();
        builder.Property(x => x.Specification).HasMaxLength(300);
        builder.Property(x => x.MinOrderQuantity).HasPrecision(15, 3);
        builder.Property(x => x.PackContentQuantity).HasPrecision(15, 3);
        builder.HasOne(x => x.PackContentUnit).WithMany().HasForeignKey(x => x.PackContentUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.PackContentUnit).AutoInclude();
        builder.HasMany(x => x.Scopes).WithOne().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid)) property.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
        }
    }
}
