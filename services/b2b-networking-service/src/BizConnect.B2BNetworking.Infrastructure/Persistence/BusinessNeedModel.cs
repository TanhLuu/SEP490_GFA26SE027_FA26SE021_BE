using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public static class BusinessNeedModel
{
    public static void Configure(ModelBuilder model)
    {
        var need = model.Entity<BusinessNeed>();
        need.ToTable("BusinessNeed");
        need.HasKey(x => x.BusinessNeedId);
        need.Property(x => x.Title).HasMaxLength(250).IsRequired();
        need.Property(x => x.Description).HasColumnType("text").IsRequired();
        need.Property(x => x.NeedType).HasMaxLength(40).IsRequired();
        need.Property(x => x.Visibility).HasMaxLength(40).IsRequired();
        need.Property(x => x.Status).HasMaxLength(20).IsRequired();
        need.Property(x => x.Version).HasColumnType("bigint").HasDefaultValue(0L).IsConcurrencyToken();
        need.Property(x => x.PublishedAt).HasColumnType("timestamp with time zone");
        need.HasIndex(x => new { x.CompanyId, x.PublishedAt });
        need.Ignore(x => x.Details);
        var scope = model.Entity<BusinessNeedScope>();
        scope.ToTable("BusinessNeedScope");
        scope.HasKey(x => new { x.BusinessNeedId, x.TenantId });
        need.HasMany(x => x.Scopes).WithOne().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Restrict);
        var saved = model.Entity<SavedPost>();
        saved.ToTable("SavedPost"); saved.HasKey(x => x.SavedPostId);
        saved.HasIndex(x => new { x.AccountId, x.CompanyId, x.BusinessNeedId }).IsUnique();
        saved.HasOne<BusinessNeed>().WithMany().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Cascade);
        foreach (var entity in new[] { need.Metadata, scope.Metadata, saved.Metadata })
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type == typeof(Guid)) property.SetColumnType("uuid");
                if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            }
    }
}
