using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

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
