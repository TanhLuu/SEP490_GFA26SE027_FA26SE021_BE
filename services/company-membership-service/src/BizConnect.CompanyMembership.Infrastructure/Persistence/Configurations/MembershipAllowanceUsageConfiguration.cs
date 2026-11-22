using System.Text.RegularExpressions;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipAllowanceUsageConfiguration : IEntityTypeConfiguration<MembershipAllowanceUsage>
{
    public void Configure(EntityTypeBuilder<MembershipAllowanceUsage> b)
    {
        b.ToTable("MembershipAllowanceUsage", t =>
        {
            t.HasCheckConstraint("CK_BenefitUsage_period", "period_end IS NULL OR period_end > period_start");
            t.HasCheckConstraint("CK_BenefitUsage_quantity", "requested_quantity > 0 AND used_snapshot >= 0 AND (limit_snapshot IS NULL OR limit_snapshot >= 0)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.BenefitCode).HasMaxLength(80).IsRequired();
        b.Property(x => x.SourceService).HasMaxLength(100).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(200).IsRequired();
        b.Property(x => x.OperationKey).HasMaxLength(64).IsRequired();
        b.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        b.Property(x => x.DenialCode).HasMaxLength(100);
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.HasIndex(x => x.ReleasesUsageId).IsUnique();
        b.HasIndex(x => new { x.OperationKey, x.CreatedAt });
        b.HasIndex(x => new { x.MembershipId, x.BenefitCode, x.PeriodStart });
        b.HasOne<Membership>().WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MembershipPackageSubscription>().WithMany().HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MembershipAllowanceUsage>().WithMany().HasForeignKey(x => x.ReleasesUsageId).OnDelete(DeleteBehavior.Restrict);
        MembershipReferenceData.Columns(b);
    }
}
