using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence;

/// <summary>Engagement scoring policy tables and their reference seed. Seed rows are ordinary data:
/// SA and associations edit them through the API; scoring never reads these literals.</summary>
public static class EngagementPolicyModel
{
    public static readonly Guid PlatformPolicyId = new("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60");
    private static readonly DateTimeOffset Seeded = new(2026, 10, 14, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Code, string Name, string Description, string Source, string Direction, decimal Weight, decimal Cap)[] Signals =
    [
        ("OWNER_SIGNED_IN", "Đăng nhập ứng dụng", "Có tài khoản chủ doanh nghiệp đăng nhập thành công trong kỳ; đây là hoạt động toàn nền tảng.", "iam-service", "POSITIVE", 15, 1),
        ("EVENTS_ATTENDED", "Check-in sự kiện", "Số sự kiện khác nhau của hiệp hội đã điểm danh trong kỳ.", "community-event-service", "POSITIVE", 10, 3),
        ("COMMUNITY_PARTICIPATIONS", "Khảo sát và biểu quyết", "Số khảo sát không ẩn danh và phiên biểu quyết đã tham gia; không lấy nội dung câu trả lời hoặc lá phiếu.", "community-event-service", "POSITIVE", 5, 2),
        ("B2B_POSTS_PUBLISHED", "Đăng bài B2B", "Số bài Muốn Mua/Muốn Bán đăng lần đầu trong kỳ và có phạm vi hiệp hội; không tính bản nháp hoặc bài riêng tư.", "b2b-networking-service", "POSITIVE", 5, 3),
        ("B2B_CONNECTIONS_MADE", "Kết nối B2B thành công", "Số kết nối được chấp nhận trong kỳ và có phạm vi hiệp hội; chỉ lấy số lượng.", "b2b-networking-service", "POSITIVE", 10, 3),
    ];

    public static readonly string[] Sources = ["community-event-service", "iam-service", "b2b-networking-service"];

    public static void Configure(ModelBuilder m)
    {
        var signal = m.Entity<EngagementSignalDefinition>();
        signal.ToTable("EngagementSignalDefinition", t =>
        {
            t.HasCheckConstraint("ck_signal_code", "code ~ '^[A-Z][A-Z0-9_]{1,63}$'");
            t.HasCheckConstraint("ck_signal_direction", "direction = 'POSITIVE'");
            t.HasCheckConstraint("ck_signal_status", "status IN ('ACTIVE','INACTIVE')");
            t.HasCheckConstraint("ck_signal_source", "source_service IN ('" + string.Join("','", Sources) + "')");
        });
        signal.HasKey(x => x.EngagementSignalDefinitionId);
        signal.HasIndex(x => x.Code).IsUnique();
        signal.Property(x => x.EngagementSignalDefinitionId).HasColumnName("engagement_signal_definition_id");
        signal.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        signal.Property(x => x.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        signal.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
        signal.Property(x => x.SourceService).HasColumnName("source_service").HasMaxLength(64).IsRequired();
        signal.Property(x => x.Direction).HasColumnName("direction").HasMaxLength(16).IsRequired();
        signal.Property(x => x.Status).HasColumnName("status").HasMaxLength(16).IsRequired();
        signal.Property(x => x.DisplayOrder).HasColumnName("display_order");
        signal.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        signal.Property(x => x.CreatedAt).HasColumnName("created_at");
        signal.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        var policy = m.Entity<EngagementRiskPolicy>();
        policy.ToTable("EngagementRiskPolicy", t =>
        {
            t.HasCheckConstraint("ck_policy_window", "window_days = 30 AND expiring_within_days BETWEEN 0 AND 366");
            t.HasCheckConstraint("ck_policy_scores", "base_score = 0 AND low_threshold BETWEEN 0 AND 100 AND medium_threshold BETWEEN 0 AND low_threshold");
            t.HasCheckConstraint("ck_policy_interval", "analysis_interval_hours BETWEEN 1 AND 8760");
        });
        policy.HasKey(x => x.EngagementRiskPolicyId);
        // One platform default (NULL tenant) and at most one override per association.
        policy.HasIndex(x => x.TenantId).IsUnique().AreNullsDistinct(false);
        policy.Property(x => x.EngagementRiskPolicyId).HasColumnName("engagement_risk_policy_id");
        policy.Property(x => x.TenantId).HasColumnName("tenant_id");
        policy.Property(x => x.WindowDays).HasColumnName("window_days");
        policy.Property(x => x.BaseScore).HasColumnName("base_score").HasPrecision(7, 2);
        policy.Property(x => x.LowThreshold).HasColumnName("low_threshold").HasPrecision(7, 2);
        policy.Property(x => x.MediumThreshold).HasColumnName("medium_threshold").HasPrecision(7, 2);
        policy.Property(x => x.ExpiringWithinDays).HasColumnName("expiring_within_days");
        policy.Property(x => x.AutoAnalysisEnabled).HasColumnName("auto_analysis_enabled");
        policy.Property(x => x.AnalysisIntervalHours).HasColumnName("analysis_interval_hours");
        policy.Property(x => x.NotifyOnHighRisk).HasColumnName("notify_on_high_risk");
        policy.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        policy.Property(x => x.UpdatedByAccountId).HasColumnName("updated_by_account_id");
        policy.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        policy.HasMany(x => x.Weights).WithOne().HasForeignKey(x => x.EngagementRiskPolicyId).OnDelete(DeleteBehavior.Cascade);

        var weight = m.Entity<EngagementRiskPolicyWeight>();
        weight.ToTable("EngagementRiskPolicyWeight", t =>
            t.HasCheckConstraint("ck_weight_values", "weight BETWEEN 0 AND 100 AND cap >= 1 AND cap <= 1000000 AND cap = trunc(cap)"));
        weight.HasKey(x => new { x.EngagementRiskPolicyId, x.SignalCode });
        weight.Property(x => x.EngagementRiskPolicyId).HasColumnName("engagement_risk_policy_id");
        weight.Property(x => x.SignalCode).HasColumnName("signal_code").HasMaxLength(64);
        weight.Property(x => x.Weight).HasColumnName("weight").HasPrecision(7, 2);
        weight.Property(x => x.Cap).HasColumnName("cap").HasPrecision(12, 2);
        weight.HasOne<EngagementSignalDefinition>().WithMany().HasForeignKey(x => x.SignalCode).HasPrincipalKey(x => x.Code).OnDelete(DeleteBehavior.Restrict);

        var risk = m.Entity<EngagementRiskProjection>();
        risk.Property(x => x.RiskProbability).HasColumnName("risk_probability").HasPrecision(9, 8);
        risk.Property(x => x.MlModelVersion).HasColumnName("ml_model_version").HasMaxLength(128);
        risk.Property(x => x.MlStatus).HasColumnName("ml_status").HasMaxLength(32);
        risk.ToTable("EngagementRiskProjection", t => t.HasCheckConstraint("ck_engagement_ml_probability", EngagementMlRules.CheckSql));
        risk.Property(x => x.AvailablePoints).HasColumnName("available_points").HasPrecision(12, 2);
        risk.Property(x => x.RenewalStatus).HasColumnName("renewal_status").HasMaxLength(16).HasDefaultValue("NONE");
        risk.Property(x => x.MembershipEndsAt).HasColumnName("membership_ends_at");
        risk.Property(x => x.Renewed).HasColumnName("renewed");
        risk.Property(x => x.PolicyVersion).HasColumnName("policy_version").HasMaxLength(64);
        risk.Property(x => x.WindowDays).HasColumnName("window_days");
        risk.Property(x => x.ContributionsJson).HasColumnName("contributions").HasColumnType("jsonb");
        risk.Property(x => x.HighRiskNotifiedAt).HasColumnName("high_risk_notified_at");

        signal.HasData(Signals.Select((s, i) => new EngagementSignalDefinition
        {
            EngagementSignalDefinitionId = ReportingRules.StableId("engagement-signal:" + s.Code), Code = s.Code, Name = s.Name,
            Description = s.Description, SourceService = s.Source, Direction = s.Direction, Status = "ACTIVE", DisplayOrder = (i + 1) * 10,
            Version = 1, CreatedAt = Seeded, UpdatedAt = Seeded
        }));
        policy.HasData(new EngagementRiskPolicy
        {
            EngagementRiskPolicyId = PlatformPolicyId, TenantId = null, WindowDays = 30, BaseScore = 0, LowThreshold = 70, MediumThreshold = 40,
            ExpiringWithinDays = 30, AutoAnalysisEnabled = true, AnalysisIntervalHours = 24, NotifyOnHighRisk = true, Version = 1, UpdatedAt = Seeded
        });
        weight.HasData(Signals.Select(s => new EngagementRiskPolicyWeight { EngagementRiskPolicyId = PlatformPolicyId, SignalCode = s.Code, Weight = s.Weight, Cap = s.Cap }));
    }
}
