using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
public sealed class BusinessRegistrationDocumentConfiguration : IEntityTypeConfiguration<BusinessRegistrationDocument>
{
    public void Configure(EntityTypeBuilder<BusinessRegistrationDocument> builder)
    {
        builder.ToTable("BusinessRegistrationDocument");
        builder.HasKey(entity => entity.DocumentId);
        builder.Property(entity => entity.DocumentId).HasColumnName("document_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.RegistrationId).HasColumnName("registration_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.DocumentType).HasColumnName("document_type").HasColumnType("varchar(80)").IsRequired().HasMaxLength(80);
        builder.Property(entity => entity.FileName).HasColumnName("file_name").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
        builder.Property(entity => entity.ObjectKey).HasColumnName("object_key").HasColumnType("varchar(500)").IsRequired().HasMaxLength(500);
        builder.Property(entity => entity.ContentType).HasColumnName("content_type").HasColumnType("varchar(120)").IsRequired().HasMaxLength(120);
        builder.Property(entity => entity.ChecksumSha256).HasColumnName("checksum_sha256").HasColumnType("varchar(64)").IsRequired().HasMaxLength(64);
        builder.Property(entity => entity.RemovedAt).HasColumnName("removed_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.UploadedAt).HasColumnName("uploaded_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<RegistrationDocumentType>().WithMany().HasForeignKey(x => x.DocumentType).HasPrincipalKey(x => x.Code).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BusinessRegistration>().WithMany().HasForeignKey(entity => entity.RegistrationId).OnDelete(DeleteBehavior.Restrict);
    }
}
