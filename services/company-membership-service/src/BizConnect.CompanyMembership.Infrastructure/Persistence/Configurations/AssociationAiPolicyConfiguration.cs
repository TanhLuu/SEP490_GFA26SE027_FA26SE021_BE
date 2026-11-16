using System.Text.RegularExpressions;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class AssociationAiPolicyConfiguration : IEntityTypeConfiguration<AssociationAiPolicy>
{
    public void Configure(EntityTypeBuilder<AssociationAiPolicy> b)
    {
        b.ToTable("AssociationAiPolicy");
        b.HasKey(x => x.ScopeKey);
        b.Property(x => x.ScopeKey).HasMaxLength(40);
        b.Property(x => x.Disclaimer).HasMaxLength(4000).IsRequired();
        b.Property(x => x.NoEvidenceMessage).HasMaxLength(4000).IsRequired();
        b.HasIndex(x => x.TenantId).IsUnique();
        b.Property(x => x.Version).IsConcurrencyToken();
        MembershipReferenceData.Columns(b);
    }
}
