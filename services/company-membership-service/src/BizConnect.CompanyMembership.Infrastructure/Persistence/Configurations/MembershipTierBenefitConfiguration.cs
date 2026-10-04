using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipTierBenefitConfiguration : IEntityTypeConfiguration<MembershipTierBenefit>
{
    public void Configure(EntityTypeBuilder<MembershipTierBenefit> builder)
    {
        builder.ToTable("MembershipTierBenefit");
        builder.HasKey(entity => entity.TierBenefitId);
        builder.Property(entity => entity.TierBenefitId).HasColumnName("tier_benefit_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TierId).HasColumnName("tier_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.BenefitName).HasColumnName("benefit_name").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(entity => entity.SortOrder).HasColumnName("sort_order").HasColumnType("integer").IsRequired().HasDefaultValue(0);
        builder.HasOne<MembershipTier>().WithMany().HasForeignKey(entity => entity.TierId).OnDelete(DeleteBehavior.Restrict);
    }
}
