using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class MeasurementUnitConfiguration : IEntityTypeConfiguration<MeasurementUnit>
{
    public void Configure(EntityTypeBuilder<MeasurementUnit> builder)
    {
        builder.ToTable("MeasurementUnit", table => table.HasCheckConstraint("CK_MeasurementUnit_Conversion",
            "(\"BaseUnitId\" IS NULL AND \"FactorToBase\" IS NULL) OR (\"BaseUnitId\" IS NOT NULL AND \"FactorToBase\" IS NOT NULL AND \"FactorToBase\" > 0 AND \"BaseUnitId\" <> \"MeasurementUnitId\")"));
        builder.HasKey(x => x.MeasurementUnitId);
        builder.Property(x => x.Code).HasMaxLength(40);
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.FactorToBase).HasPrecision(24, 10);
        builder.HasOne(x => x.BaseUnit).WithMany().HasForeignKey(x => x.BaseUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Property(x => x.Version).IsConcurrencyToken();
        foreach (var property in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid)) property.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
        }
    }
}
