using BizConnect.B2BNetworking.Domain;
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
        need.Ignore(x => x.Details); need.Ignore(x => x.Trade);
        need.Property(x => x.PriceBasis).HasMaxLength(20).HasDefaultValue("TOTAL");
        need.Property(x => x.Price).HasPrecision(18, 2);
        need.Property(x => x.Quantity).HasPrecision(15, 3); need.Property(x => x.Location).HasMaxLength(300);
        need.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
        need.Navigation(x => x.Unit).AutoInclude();
        var unit = model.Entity<MeasurementUnit>();
        unit.ToTable("MeasurementUnit"); unit.HasKey(x => x.MeasurementUnitId);
        unit.Property(x => x.Code).HasMaxLength(40); unit.Property(x => x.Name).HasMaxLength(100);
        unit.HasIndex(x => x.Code).IsUnique(); unit.Property(x => x.Version).IsConcurrencyToken();
        var policy = model.Entity<BusinessPostPolicy>();
        policy.ToTable("BusinessPostPolicy", table => table.HasCheckConstraint("CK_BusinessPostPolicy_Value", "\"Id\" = 1 AND \"DefaultLifetimeDays\" BETWEEN 1 AND 365"));
        policy.HasKey(x => x.Id); policy.Property(x => x.Id).ValueGeneratedNever();
        policy.Property(x => x.Version).IsConcurrencyToken();
        var scope = model.Entity<BusinessNeedScope>();
        scope.ToTable("BusinessNeedScope");
        scope.HasKey(x => new { x.BusinessNeedId, x.TenantId });
        need.HasMany(x => x.Scopes).WithOne().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Restrict);
        var saved = model.Entity<SavedPost>();
        saved.ToTable("SavedPost"); saved.HasKey(x => x.SavedPostId);
        saved.HasIndex(x => new { x.AccountId, x.CompanyId, x.BusinessNeedId }).IsUnique();
        saved.HasOne<BusinessNeed>().WithMany().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Cascade);
        foreach (var entity in new[] { need.Metadata, scope.Metadata, saved.Metadata, unit.Metadata, policy.Metadata })
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type == typeof(Guid)) property.SetColumnType("uuid");
                if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            }
    }
}
