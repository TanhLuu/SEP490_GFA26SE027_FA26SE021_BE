using System.Text.RegularExpressions;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class AssociationKnowledgeDocumentConfiguration : IEntityTypeConfiguration<AssociationKnowledgeDocument>
{
    public void Configure(EntityTypeBuilder<AssociationKnowledgeDocument> b)
    {
        b.ToTable("AssociationKnowledgeDocument", t => t.HasCheckConstraint("CK_KnowledgeDocument_status", "status IN ('PROCESSING','ACTIVE','FAILED','INACTIVE')"));
        b.ToTable("AssociationKnowledgeDocument", t => t.HasCheckConstraint("CK_KnowledgeDocument_file_type", "detected_file_type IS NULL OR detected_file_type IN ('TXT','PDF','DOCX','DOC')"));
        b.HasKey(x => x.DocumentId);
        b.Property(x => x.DocumentId).ValueGeneratedNever();
        b.Property(x => x.Title).HasMaxLength(256).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.DetectedFileType).HasMaxLength(20);
        b.Property(x => x.OriginalFileContent).HasColumnType("bytea");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(x => x.FailureCode).HasMaxLength(100);
        b.Property(x => x.Version).IsConcurrencyToken();
        b.HasIndex(x => new { x.TenantId, x.Status });
        MembershipReferenceData.Columns(b);
    }
}
