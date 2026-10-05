using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipApplicationRequirementConfiguration : IEntityTypeConfiguration<MembershipApplicationRequirement>
{
    public void Configure(EntityTypeBuilder<MembershipApplicationRequirement> builder)
    {
        builder.ToTable("MembershipApplicationRequirement", table =>
        {
            table.HasCheckConstraint("CK_MembershipApplicationRequirement_requirement_type_snapshot", "\"requirement_type_snapshot\" IN ('INFORMATION', 'DOCUMENT')");
        });
        builder.HasKey(entity => entity.ApplicationRequirementId);
        builder.Property(entity => entity.ApplicationRequirementId).HasColumnName("application_requirement_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.ApplicationId).HasColumnName("application_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.RequirementId).HasColumnName("requirement_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.RequirementCodeSnapshot).HasColumnName("requirement_code_snapshot").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        builder.Property(entity => entity.RequirementNameSnapshot).HasColumnName("requirement_name_snapshot").HasColumnType("varchar(200)").IsRequired().HasMaxLength(200);
        builder.Property(entity => entity.RequirementTypeSnapshot).HasColumnName("requirement_type_snapshot").HasColumnType("varchar(20)").HasConversion<string>().IsRequired().HasMaxLength(20);
        builder.Property(entity => entity.IsRequiredSnapshot).HasColumnName("is_required_snapshot").HasColumnType("boolean").IsRequired();
        builder.Property(entity => entity.ResponseText).HasColumnName("response_text").HasColumnType("text");
        builder.Property(entity => entity.CompletedAt).HasColumnName("completed_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<MembershipApplication>().WithMany().HasForeignKey(entity => entity.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipRequirement>().WithMany().HasForeignKey(entity => entity.RequirementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.ApplicationId, entity.RequirementId }).IsUnique();
    }
}
