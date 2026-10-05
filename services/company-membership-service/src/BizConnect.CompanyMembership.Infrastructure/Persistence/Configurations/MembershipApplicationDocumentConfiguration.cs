using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class MembershipApplicationDocumentConfiguration : IEntityTypeConfiguration<MembershipApplicationDocument>
{
    public void Configure(EntityTypeBuilder<MembershipApplicationDocument> builder)
    {
        builder.ToTable("MembershipApplicationDocument");
        builder.HasKey(entity => entity.DocumentId);
        builder.Property(entity => entity.DocumentId).HasColumnName("document_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.ApplicationId).HasColumnName("application_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ApplicationRequirementId).HasColumnName("application_requirement_id").HasColumnType("uuid");
        builder.Property(entity => entity.DocumentType).HasColumnName("document_type").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        builder.Property(entity => entity.FileName).HasColumnName("file_name").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
        builder.Property(entity => entity.ObjectKey).HasColumnName("object_key").HasColumnType("varchar(500)").IsRequired().HasMaxLength(500);
        builder.Property(entity => entity.ChecksumSha256).HasColumnName("checksum_sha256").HasColumnType("varchar(64)").IsRequired().HasMaxLength(64);
        builder.Property(entity => entity.UploadedAt).HasColumnName("uploaded_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<MembershipApplication>().WithMany().HasForeignKey(entity => entity.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MembershipApplicationRequirement>().WithMany().HasForeignKey(entity => entity.ApplicationRequirementId).OnDelete(DeleteBehavior.Restrict);
    }
}
