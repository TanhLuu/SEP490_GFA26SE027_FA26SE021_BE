using BizConnect.CommunityEvent.Domain.Voting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class VotingOptionConfiguration : IEntityTypeConfiguration<VotingOption>
{
    public void Configure(EntityTypeBuilder<VotingOption> b)
    {
        VotingColumns.Map(b, "voting_options", nameof(VotingOption.VotingOptionId));
        b.Property(o => o.OptionText).HasMaxLength(500).IsRequired();
    }
}
