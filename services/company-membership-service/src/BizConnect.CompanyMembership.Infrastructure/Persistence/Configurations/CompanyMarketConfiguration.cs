using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyMarketConfiguration : IEntityTypeConfiguration<CompanyMarket>
{
    public void Configure(EntityTypeBuilder<CompanyMarket> builder)
    {
        builder.ToTable("CompanyMarket", table =>
        {
            table.HasCheckConstraint("CK_CompanyMarket_market_type", "\"market_type\" IN ('DOMESTIC_REGION', 'COUNTRY', 'EXPORT_MARKET')");
        });
        builder.HasKey(entity => entity.CompanyMarketId);
        builder.Property(entity => entity.CompanyMarketId).HasColumnName("company_market_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.MarketType).HasColumnName("market_type").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.MarketCode).HasColumnName("market_code").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
        builder.Property(entity => entity.MarketName).HasColumnName("market_name").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        builder.Property(entity => entity.IsPrimary).HasColumnName("is_primary").HasColumnType("boolean").IsRequired();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.CompanyId, entity.MarketType, entity.MarketCode }).IsUnique();
    }
}
