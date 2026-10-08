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
        need.Ignore(x => x.Details);
        var scope = model.Entity<BusinessNeedScope>();
        scope.ToTable("BusinessNeedScope");
        scope.HasKey(x => new { x.BusinessNeedId, x.TenantId });
        need.HasMany(x => x.Scopes).WithOne().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Restrict);
        foreach (var entity in new[] { need.Metadata, scope.Metadata })
            foreach (var property in entity.GetProperties())
            {
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type == typeof(Guid)) property.SetColumnType("uuid");
                if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            }
    }
}
