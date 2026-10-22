using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

/// <summary>One row per association (A3). Lives in the association schema; tenant_id keeps row-level security.</summary>
public sealed class MembershipReminderPolicyConfiguration : IEntityTypeConfiguration<MembershipReminderPolicy>
{
    public void Configure(EntityTypeBuilder<MembershipReminderPolicy> b)
    {
        b.ToTable("MembershipReminderPolicy", t => t.HasCheckConstraint("CK_MembershipReminderPolicy_days",
            "cardinality(days_before) <= 6 AND 1 <= ALL(days_before) AND 60 >= ALL(days_before)"));
        b.HasKey(x => x.TenantId); b.Property(x => x.TenantId).ValueGeneratedNever();
        b.Property(x => x.DaysBefore).HasColumnType("integer[]").IsRequired();
        b.Property(x => x.Version).IsConcurrencyToken();
        MembershipReferenceData.Columns(b);
    }
}
