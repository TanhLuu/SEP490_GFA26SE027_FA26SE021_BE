using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class NeedRecommendationItemConfiguration : IEntityTypeConfiguration<NeedRecommendationItem>
{
    public void Configure(EntityTypeBuilder<NeedRecommendationItem> builder)
    {
        builder.ToTable("NeedRecommendationItem", table => table.HasCheckConstraint("CK_NeedRecommendationItem_MatchedPost",
            "(\"MatchedPostId\" IS NULL AND \"MatchedPostVersion\" IS NULL) OR (\"MatchedPostId\" IS NOT NULL AND \"MatchedPostVersion\" IS NOT NULL AND \"MatchedPostVersion\" >= 0)"));
        builder.HasKey(x => new { x.BusinessNeedId, x.TenantId, x.CompanyId });
        builder.HasOne<CompanySearchProjection>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.CompanyId);
        builder.Property(x => x.ScoreKind).HasMaxLength(32).HasDefaultValue("LEXICAL_FTS").IsRequired();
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
