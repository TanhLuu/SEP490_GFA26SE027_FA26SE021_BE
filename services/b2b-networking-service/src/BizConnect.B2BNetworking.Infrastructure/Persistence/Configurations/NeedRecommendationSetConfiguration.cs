using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class NeedRecommendationSetConfiguration : IEntityTypeConfiguration<NeedRecommendationSet>
{
    public void Configure(EntityTypeBuilder<NeedRecommendationSet> builder)
    {
        builder.ToTable("NeedRecommendationSet");
        builder.HasKey(x => new { x.BusinessNeedId, x.TenantId });
        State(builder);
        builder.HasOne<BusinessNeedScope>().WithMany().HasForeignKey(x => new { x.BusinessNeedId, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Items).WithOne().HasForeignKey(x => new { x.BusinessNeedId, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        foreach (var property in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid)) property.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            if (type == typeof(long)) property.SetColumnType("bigint");
            if (type == typeof(double)) property.SetColumnType("double precision");
        }
    }

    private static void State<T>(EntityTypeBuilder<T> set) where T : RecommendationSetState
    {
        set.Property(x => x.LastErrorCode).HasMaxLength(80);
        set.Property(x => x.CandidateSetVersion).HasMaxLength(64);
        set.Property(x => x.Attempts).HasDefaultValue(0);
        set.Property(x => x.Version).HasDefaultValue(0L).IsConcurrencyToken();
        set.HasIndex(x => x.DirtySince);
    }
}
