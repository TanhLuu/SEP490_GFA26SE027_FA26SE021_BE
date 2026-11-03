using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

/// <summary>
/// Last AI candidate projection this service sent for an association member (B2B-side mirror of AI state,
/// used to send only changed profiles and to deactivate members that are no longer eligible).
/// No foreign key: a row must outlive its Company projection until the AI candidate is deactivated.
/// </summary>
public sealed class AiCandidateSync
{
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public string ProjectedVersion { get; set; } = "";
    public DateTimeOffset ProjectedAt { get; set; }
}

// Recommendation lists are derived data: they cascade with their subject and with the recommended company.
public static class RecommendationModel
{
    public static void Configure(ModelBuilder model)
    {
        var needSet = model.Entity<NeedRecommendationSet>();
        needSet.ToTable("NeedRecommendationSet");
        needSet.HasKey(x => new { x.BusinessNeedId, x.TenantId });
        State(needSet);
        needSet.HasOne<BusinessNeedScope>().WithMany().HasForeignKey(x => new { x.BusinessNeedId, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        needSet.HasMany(x => x.Items).WithOne().HasForeignKey(x => new { x.BusinessNeedId, x.TenantId }).OnDelete(DeleteBehavior.Cascade);
        var needItem = model.Entity<NeedRecommendationItem>();
        needItem.ToTable("NeedRecommendationItem", table => table.HasCheckConstraint("CK_NeedRecommendationItem_MatchedPost",
            "(\"MatchedPostId\" IS NULL AND \"MatchedPostVersion\" IS NULL) OR (\"MatchedPostId\" IS NOT NULL AND \"MatchedPostVersion\" IS NOT NULL AND \"MatchedPostVersion\" >= 0)"));
        needItem.HasKey(x => new { x.BusinessNeedId, x.TenantId, x.CompanyId });
        needItem.HasOne<CompanySearchProjection>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
        needItem.HasIndex(x => x.CompanyId);
        needItem.Property(x => x.ScoreKind).HasMaxLength(32).HasDefaultValue("LEXICAL_FTS").IsRequired();

        var feedback = model.Entity<NeedRecommendationFeedback>();
        feedback.ToTable("NeedRecommendationFeedback");
        feedback.HasKey(x => new { x.BusinessNeedId, x.RecommendedCompanyId });
        feedback.HasOne<BusinessNeed>().WithMany().HasForeignKey(x => x.BusinessNeedId).OnDelete(DeleteBehavior.Cascade);
        feedback.HasOne<CompanySearchProjection>().WithMany().HasForeignKey(x => x.RecommendedCompanyId).OnDelete(DeleteBehavior.Cascade);
        feedback.HasIndex(x => x.RecommendedCompanyId);

        var sync = model.Entity<AiCandidateSync>();
        sync.ToTable("AiCandidateSync");
        sync.HasKey(x => new { x.TenantId, x.CompanyId });
        sync.Property(x => x.ProjectedVersion).HasMaxLength(64).IsRequired();

        foreach (var entity in new[] { needSet.Metadata, needItem.Metadata, feedback.Metadata, sync.Metadata })
            foreach (var property in entity.GetProperties())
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
