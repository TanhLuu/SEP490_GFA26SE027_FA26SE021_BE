using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

internal static class CompanyCatalogModel
{
    public static void Configure(ModelBuilder model)
    {
        var item = model.Entity<CompanyCatalogItem>();
        // Catalog belongs to the company, reused across its associations. Discovery
        // checks both memberships; the shared projection is not its foreign owner.
        item.ToTable("CompanyCatalogItem", "public", table =>
        {
            table.HasCheckConstraint("CK_CompanyCatalogItem_Kind", "\"Kind\" IN ('PRODUCT','SERVICE')");
            table.HasCheckConstraint("CK_CompanyCatalogItem_Status", "\"Status\" IN ('ACTIVE','HIDDEN')");
            table.HasCheckConstraint("CK_CompanyCatalogItem_Price", "\"Price\" IS NULL OR \"Price\" >= 0");
            table.HasCheckConstraint("CK_CompanyCatalogItem_Name", "length(trim(\"Name\")) > 0");
            table.HasCheckConstraint("CK_CompanyCatalogItem_Version", "\"Version\" > 0");
        });
        item.HasKey(x => x.CatalogItemId);
        item.Property(x => x.Kind).HasMaxLength(20).IsRequired();
        item.Property(x => x.Name).HasMaxLength(160).IsRequired();
        item.Property(x => x.Description).HasMaxLength(4000);
        item.Property(x => x.Status).HasMaxLength(20).IsRequired();
        item.Property(x => x.Price).HasPrecision(18, 2);
        item.Property(x => x.Version).IsConcurrencyToken();
        item.Property(x => x.CreatedAt).HasColumnType("timestamp with time zone");
        item.Property(x => x.UpdatedAt).HasColumnType("timestamp with time zone");
        item.HasIndex(x => new { x.CompanyId, x.Status });
        item.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
