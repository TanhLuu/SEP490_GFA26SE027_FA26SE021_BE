using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;
internal static class VotingColumns
{
    public static void Map<T>(EntityTypeBuilder<T> builder, string table, string key)
        where T : class
    {
        builder.ToTable(table);
        builder.HasKey(key);
        builder.Property<Guid>(key).ValueGeneratedNever();
        foreach (var property in typeof(T).GetProperties().Where(p => p.PropertyType != typeof(IReadOnlyCollection<VotingOption>)))
        {
            var name = System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
            var mapped = builder.Property(property.Name).HasColumnName(name);
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (type == typeof(Guid))
                mapped.HasColumnType("uuid");
            if (type == typeof(DateTimeOffset))
                mapped.HasColumnType("timestamp with time zone");
            if (type == typeof(int))
                mapped.HasColumnType("integer");
            if (type == typeof(bool))
                mapped.HasColumnType("boolean");
        }
    }
}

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

public sealed class VotingOptionConfiguration : IEntityTypeConfiguration<VotingOption>
{
    public void Configure(EntityTypeBuilder<VotingOption> b)
    {
        VotingColumns.Map(b, "voting_options", nameof(VotingOption.VotingOptionId));
        b.Property(o => o.OptionText).HasMaxLength(500).IsRequired();
    }
}

public sealed class VoteEligibilityConfiguration : IEntityTypeConfiguration<VoteEligibility>
{
    public void Configure(EntityTypeBuilder<VoteEligibility> b)
    {
        VotingColumns.Map(b, "vote_eligibilities", nameof(VoteEligibility.VoteEligibilityId));
        b.HasOne<VotingSession>().WithMany().HasForeignKey(e => e.VotingSessionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(e => new { e.VotingSessionId, e.MembershipId }).IsUnique().HasDatabaseName("ux_vote_eligibilities_session_membership");
    }
}

public sealed class VoteParticipationConfiguration : IEntityTypeConfiguration<VoteParticipation>
{
    public void Configure(EntityTypeBuilder<VoteParticipation> b)
    {
        VotingColumns.Map(b, "vote_participations", nameof(VoteParticipation.VoteParticipationId));
        b.Property(p => p.HasVoted).HasDefaultValue(false);
        b.HasOne<VoteEligibility>().WithOne().HasForeignKey<VoteParticipation>(p => p.VoteEligibilityId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => p.VoteEligibilityId).IsUnique().HasDatabaseName("ux_vote_participations_eligibility");
        b.ToTable("vote_participations", t => t.HasCheckConstraint("ck_vote_participation_state", "(has_voted = false AND voted_at IS NULL) OR (has_voted = true AND voted_at IS NOT NULL)"));
    }
}

public sealed class BallotConfiguration : IEntityTypeConfiguration<Ballot>
{
    public void Configure(EntityTypeBuilder<Ballot> b)
    {
        VotingColumns.Map(b, "ballots", nameof(Ballot.BallotId));
        b.HasOne<VotingSession>().WithMany().HasForeignKey(v => v.VotingSessionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<VotingOption>().WithMany().HasForeignKey(v => v.VotingOptionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(v => new { v.VotingSessionId, v.VotingOptionId }).HasDatabaseName("ix_ballots_session_option");
    }
}
