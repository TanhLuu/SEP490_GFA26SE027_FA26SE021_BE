using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class AssociationRegistrationDocumentConfiguration
    : IEntityTypeConfiguration<AssociationRegistrationDocument>
{
    public void Configure(EntityTypeBuilder<AssociationRegistrationDocument> builder)
    {
        builder.ToTable("association_registration_documents");
        builder.HasKey(document => document.AssociationRegistrationDocumentId);

        builder.Property(document => document.AssociationRegistrationDocumentId)
            .HasColumnName("association_registration_document_id")
            .ValueGeneratedNever();
        builder.Property(document => document.AssociationRegistrationId)
            .HasColumnName("association_registration_id")
            .IsRequired();
        builder.Property(document => document.DocumentType)
            .HasColumnName("document_type")
            .HasMaxLength(50)
            .IsRequired();
        builder.Property(document => document.FileName)
            .HasColumnName("file_name")
            .HasMaxLength(255)
            .IsRequired();
        builder.Property(document => document.ObjectKey)
            .HasColumnName("object_key")
            .HasMaxLength(500)
            .IsRequired();
        builder.Property(document => document.MimeType)
            .HasColumnName("mime_type")
            .HasMaxLength(120);
        builder.Property(document => document.Checksum)
            .HasColumnName("checksum")
            .HasMaxLength(128);
        builder.Property(document => document.UploadedByAccountId)
            .HasColumnName("uploaded_by_account_id")
            .IsRequired();
        builder.Property(document => document.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasOne(document => document.Registration)
            .WithMany(registration => registration.Documents)
            .HasForeignKey(document => document.AssociationRegistrationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(document => document.AssociationRegistrationId)
            .HasDatabaseName("ix_association_registration_documents_registration_id");
        builder.HasIndex(document => new
        {
            document.AssociationRegistrationId,
            document.DocumentType
        })
            .HasDatabaseName("ix_association_registration_documents_registration_type");
    }
}
