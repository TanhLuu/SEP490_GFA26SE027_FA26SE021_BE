using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class CompanySearchProjectionConfiguration : IEntityTypeConfiguration<CompanySearchProjection>
{
    public void Configure(EntityTypeBuilder<CompanySearchProjection> builder)
    {
        builder.ToTable("CompanySearchProjection");
        builder.HasKey(x => x.CompanyId);
        builder.Property(x => x.DisplayName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Description).HasColumnType("text");
        builder.Property(x => x.LogoObjectKey).HasMaxLength(500);
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
    }
}
