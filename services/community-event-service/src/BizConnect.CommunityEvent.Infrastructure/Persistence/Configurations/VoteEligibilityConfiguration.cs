using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class VoteEligibilityConfiguration : IEntityTypeConfiguration<VoteEligibility>
{
    public void Configure(EntityTypeBuilder<VoteEligibility> b)
    {
        VotingColumns.Map(b, "vote_eligibilities", nameof(VoteEligibility.VoteEligibilityId));
        b.HasOne<VotingSession>().WithMany().HasForeignKey(e => e.VotingSessionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(e => new { e.VotingSessionId, e.MembershipId }).IsUnique().HasDatabaseName("ux_vote_eligibilities_session_membership");
    }
}
