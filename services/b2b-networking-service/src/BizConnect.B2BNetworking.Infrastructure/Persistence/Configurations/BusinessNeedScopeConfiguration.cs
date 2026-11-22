using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class BusinessNeedScopeConfiguration : IEntityTypeConfiguration<BusinessNeedScope>
{
    public void Configure(EntityTypeBuilder<BusinessNeedScope> builder)
    {
        builder.ToTable("BusinessNeedScope");
        builder.HasKey(x => new { x.BusinessNeedId, x.TenantId });
        foreach (var property in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid)) property.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
        }
    }
}
