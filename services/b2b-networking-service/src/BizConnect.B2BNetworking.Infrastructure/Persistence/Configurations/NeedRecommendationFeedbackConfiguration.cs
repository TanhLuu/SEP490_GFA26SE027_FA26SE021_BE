using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class NeedRecommendationFeedbackConfiguration : IEntityTypeConfiguration<NeedRecommendationFeedback>
{
    public void Configure(EntityTypeBuilder<NeedRecommendationFeedback> builder)
    {
        builder.ToTable("NeedRecommendationFeedback");
        builder.HasKey(x => new { x.BusinessNeedId, x.RecommendedCompanyId });
        builder.HasOne<BusinessNeed>().WithMany().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CompanySearchProjection>().WithMany().HasForeignKey(x => x.RecommendedCompanyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.RecommendedCompanyId);
        foreach (var property in builder.Metadata.GetProperties())
        {
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type == typeof(Guid)) property.SetColumnType("uuid");
            if (type == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
            if (type == typeof(long)) property.SetColumnType("bigint");
            if (type == typeof(double)) property.SetColumnType("double precision");
        }
    }
}
