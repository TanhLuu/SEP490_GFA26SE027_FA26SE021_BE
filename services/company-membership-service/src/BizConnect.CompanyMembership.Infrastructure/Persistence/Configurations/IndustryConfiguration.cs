using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class IndustryConfiguration : IEntityTypeConfiguration<Industry>
{
    public void Configure(EntityTypeBuilder<Industry> builder)
    {
        builder.ToTable("Industry", table =>
        {
            table.HasCheckConstraint("CK_Industry_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(entity => entity.IndustryId);
        builder.Property(entity => entity.IndustryId).HasColumnName("industry_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.Code).HasColumnName("code").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        builder.Property(entity => entity.Name).HasColumnName("name").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.ParentIndustryId).HasColumnName("parent_industry_id").HasColumnType("uuid");
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.HasOne<Industry>().WithMany().HasForeignKey(entity => entity.ParentIndustryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => entity.Code).IsUnique();
    }
}
