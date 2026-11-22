using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class CompanyMembershipProjectionConfiguration : IEntityTypeConfiguration<CompanyMembershipProjection>
{
    public void Configure(EntityTypeBuilder<CompanyMembershipProjection> builder)
    {
        builder.ToTable("CompanyMembershipProjection");
        builder.HasKey(x => x.MembershipId);
        builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.CompanyId);
    }
}
