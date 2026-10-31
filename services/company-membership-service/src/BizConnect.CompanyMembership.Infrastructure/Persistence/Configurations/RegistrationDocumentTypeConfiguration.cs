using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;
public sealed class RegistrationDocumentTypeConfiguration : IEntityTypeConfiguration<RegistrationDocumentType>
{
    public void Configure(EntityTypeBuilder<RegistrationDocumentType> b)
    {
        b.ToTable("RegistrationDocumentType", t => {
            t.HasCheckConstraint("CK_RegistrationDocumentType_status", "\"status\" IN ('ACTIVE','INACTIVE')");
            t.HasCheckConstraint("CK_RegistrationDocumentType_required",
                "(NOT \"is_required\" OR (\"status\" = 'ACTIVE' AND \"for_business\")) AND (NOT \"required_for_association\" OR (\"status\" = 'ACTIVE' AND \"for_association\"))");
            t.HasCheckConstraint("CK_RegistrationDocumentType_audience", "\"status\" <> 'ACTIVE' OR \"for_business\" OR \"for_association\"");
            t.HasCheckConstraint("CK_RegistrationDocumentType_name", "length(trim(\"name\")) > 0");
        });
        b.HasKey(x => x.DocumentTypeId);
        b.Property(x => x.DocumentTypeId).HasColumnName("document_type_id").ValueGeneratedNever();
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(80).IsRequired();
        b.HasAlternateKey(x => x.Code);
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasConversion<string>();
        b.Property(x => x.IsRequired).HasColumnName("is_required");
        b.Property(x => x.ForBusiness).HasColumnName("for_business").HasDefaultValue(true);
        b.Property(x => x.ForAssociation).HasColumnName("for_association").HasDefaultValue(false);
        b.Property(x => x.RequiredForAssociation).HasColumnName("required_for_association").HasDefaultValue(false);
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.HasData(new RegistrationDocumentType { DocumentTypeId = Guid.Parse("b836c745-9d49-4a54-8578-02f5d1ad0001"), Code = "BUSINESS_REGISTRATION_CERTIFICATE", Name = "Giấy chứng nhận đăng ký doanh nghiệp", Description = "Giấy tờ bắt buộc để xét duyệt hồ sơ doanh nghiệp.", Status = ActiveStatus.ACTIVE, IsRequired = true },
            new RegistrationDocumentType { DocumentTypeId = Guid.Parse("b836c745-9d49-4a54-8578-02f5d1ad0002"), Code = "EVIDENCE", Name = "Tài liệu bổ sung", Status = ActiveStatus.ACTIVE });
    }
}
