using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;
public sealed partial class Report5PersistenceTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-COMPANY-001: Database uniqueness prevents duplicate industry catalog entries")]
    public async Task Industry_duplicate_is_rejected()
    {
        var code = "R5" + Guid.NewGuid().ToString("N")[..8];
        await using (var db = fixture.Open())
        {
            db.Industries.Add(new() { IndustryId = Guid.NewGuid(), Code = code, Name = "Kiểm thử", Status = ActiveStatus.ACTIVE });
            await db.SaveChangesAsync();
        }

        await using var duplicate = fixture.Open();
        duplicate.Industries.Add(new() { IndustryId = Guid.NewGuid(), Code = code, Name = "Trùng", Status = ActiveStatus.ACTIVE });
        await Report5Fixture.Reject(() => duplicate.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
    }

    [Fact(DisplayName = "IT-COMPANY-002: Catalog FK prevents orphan company industry relationships")]
    public async Task Industry_reference_must_exist()
    {
        await using var db = fixture.Open();
        db.CompanyIndustrys.Add(new() { CompanyId = Guid.NewGuid(), IndustryId = Guid.NewGuid() });
        await Report5Fixture.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact(DisplayName = "IT-COMPANY-003: API rejects anonymous registration administration and private company profile reads")]
    public async Task Api_protects_company_data()
    {
        await using var api = fixture.Api();
        await api.AssertAnonymousDenied("/api/admin/business-registrations", $"/api/companies/{Guid.NewGuid()}");
    }
}
