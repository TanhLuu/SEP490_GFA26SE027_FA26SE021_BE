using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyProfileChangeConfiguration : IEntityTypeConfiguration<CompanyProfileChange>
{
    public const string ValuePurpose = "company.profile_change";
    public void Configure(EntityTypeBuilder<CompanyProfileChange> builder)
    {
        builder.ToTable("CompanyProfileChange", table => table.HasCheckConstraint("CK_CompanyProfileChange_source", "\"source\" IN ('OWNER_EDIT', 'CASE_APPROVED')"));
        builder.HasKey(entity => entity.ChangeId);
        builder.Property(entity => entity.ChangeId).HasColumnName("change_id").HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.Field).HasColumnName("field").HasColumnType("varchar(40)").IsRequired().HasMaxLength(40);
        builder.Property(entity => entity.OldValue).HasColumnName("old_value").HasColumnType("text").IsPersonalData(ValuePurpose);
        builder.Property(entity => entity.NewValue).HasColumnName("new_value").HasColumnType("text").IsPersonalData(ValuePurpose);
        builder.Property(entity => entity.Source).HasColumnName("source").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.CaseId).HasColumnName("case_id").HasColumnType("uuid");
        builder.Property(entity => entity.ChangedByAccountId).HasColumnName("changed_by_account_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.CompanyId, entity.ChangedAt });
    }
}
