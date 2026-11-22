using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class CompanyIndustryProjectionConfiguration : IEntityTypeConfiguration<CompanyIndustryProjection>
{
    public void Configure(EntityTypeBuilder<CompanyIndustryProjection> builder)
    {
        builder.ToTable("CompanyIndustryProjection");
        builder.HasKey(x => new { x.CompanyId, x.IndustryId });
        builder.Property(x => x.IndustryName).HasMaxLength(200).IsRequired();
    }
}
