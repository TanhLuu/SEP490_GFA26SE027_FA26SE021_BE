using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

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
