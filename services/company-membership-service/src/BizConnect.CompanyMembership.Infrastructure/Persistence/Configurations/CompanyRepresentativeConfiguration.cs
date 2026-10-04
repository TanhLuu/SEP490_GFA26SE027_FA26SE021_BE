using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyRepresentativeConfiguration : IEntityTypeConfiguration<CompanyRepresentative>
{
    public void Configure(EntityTypeBuilder<CompanyRepresentative> builder)
    {
        builder.ToTable("CompanyRepresentative", table =>
        {
            table.HasCheckConstraint("CK_CompanyRepresentative_status", "\"status\" IN ('ACTIVE', 'INACTIVE')");
        });
        builder.HasKey(entity => entity.RepresentativeId);
        builder.Property(entity => entity.RepresentativeId).HasColumnName("representative_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.FullNameSnapshot).HasColumnName("full_name_snapshot").HasColumnType("varchar(150)").IsRequired().HasMaxLength(150);
        builder.Property(entity => entity.PositionTitle).HasColumnName("position_title").HasColumnType("varchar(150)").HasMaxLength(150);
        builder.Property(entity => entity.IsPrimary).HasColumnName("is_primary").HasColumnType("boolean").IsRequired();
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.CompanyId, entity.AccountId }).IsUnique();
    }
}
