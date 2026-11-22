using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public static partial class TestData
{
    public static readonly DateTimeOffset Now = new(2026,11,3,3,0,0,TimeSpan.Zero);
    public static readonly Guid AccountId=Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid CompanyId=Guid.Parse("00000000-0000-0000-0000-000000000002");
    public static readonly Guid TenantId=Guid.Parse("00000000-0000-0000-0000-000000000003");
    public static Company Company(CompanyStatus status=CompanyStatus.ACTIVE) => new() { CompanyId=CompanyId,TaxId="0123456789",LegalName="Hoa Binh Trading Company",DisplayName="Hoa Binh Trading",Email="office@example.com",Phone="0901234567",Address="Hoa Binh",Status=status,FoundedDate=new(2020,1,1),Description="Business services",VerifiedAt=Now.AddDays(-30),CreatedAt=Now.AddDays(-40),UpdatedAt=Now.AddDays(-30),Version=3 };
    public static Industry Industry(string code="IT") => new() { IndustryId=Guid.NewGuid(),Code=code,Name="Technology",Status=ActiveStatus.ACTIVE };
    public static RegistrationDocumentType DocumentType(string code="ESTABLISHMENT") => new() { DocumentTypeId=Guid.NewGuid(),Code=code,Name="Establishment decision",Status=ActiveStatus.ACTIVE,ForBusiness=true,ForAssociation=true,Version=1 };
}
