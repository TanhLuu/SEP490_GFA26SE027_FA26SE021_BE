using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class VotingSessionConfiguration : IEntityTypeConfiguration<VotingSession>
{
    public void Configure(EntityTypeBuilder<VotingSession> b)
    {
        VotingColumns.Map(b, "voting_sessions", nameof(VotingSession.VotingSessionId));
        b.ToTable("voting_sessions", t =>
        {
            t.HasCheckConstraint("ck_voting_description_length", "description IS NULL OR length(description) <= 10000");
        });
        b.Property(s => s.Title).HasMaxLength(250).IsRequired();
        b.Property(s => s.Description).HasColumnType("text");
        b.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(s => s.ResultVisibility).HasConversion<string>().HasMaxLength(30).IsRequired();
        b.Property(s => s.DecisionRule).HasMaxLength(30).IsRequired();
        b.Property(s => s.CancellationReason).HasMaxLength(500);
        b.Property(s => s.CloseReason).HasMaxLength(500);
        b.Property(s => s.EligibilitySnapshotError).HasMaxLength(64);
        b.Property(s => s.MinimumTurnoutPercent).HasColumnType("numeric(5,2)").HasPrecision(5, 2);
        b.Property(s => s.ThresholdPercent).HasColumnType("numeric(5,2)").HasPrecision(5, 2);
        b.HasMany(s => s.Options).WithOne().HasForeignKey(o => o.VotingSessionId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(s => s.Options).HasField("_options").UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(s => new { s.TenantId, s.Status, s.CreatedAt }).HasDatabaseName("ix_voting_sessions_tenant_status_created_at");
        b.ToTable("voting_sessions", t =>
        {
            t.HasCheckConstraint("ck_voting_status", "status IN ('DRAFT', 'OPEN', 'CLOSED', 'CANCELLED')");
            t.HasCheckConstraint("ck_voting_minimum_turnout", "minimum_turnout_percent IS NULL OR (minimum_turnout_percent > 0 AND minimum_turnout_percent <= 100)");
            t.HasCheckConstraint("ck_voting_window", "opens_at < closes_at");
            t.HasCheckConstraint("ck_voting_visibility", "result_visibility IN ('INTERNAL_ONLY', 'PUBLISHED_AFTER_CLOSE')");
            t.HasCheckConstraint("ck_voting_decision", "(decision_rule IN ('NONE', 'HIGHEST_VOTES', 'SIMPLE_MAJORITY') AND threshold_percent IS NULL) OR (decision_rule = 'SUPERMAJORITY_PERCENT' AND threshold_percent IS NOT NULL AND threshold_percent > 0 AND threshold_percent <= 100)");
        });
    }
}
