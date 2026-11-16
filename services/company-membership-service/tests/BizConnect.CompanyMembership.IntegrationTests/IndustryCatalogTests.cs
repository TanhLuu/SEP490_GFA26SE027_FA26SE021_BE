using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

// Feature 8 "Company registration and membership" of the Test Report.
public sealed class IndustryCatalogTests(CompanyDatabase fixture) : IClassFixture<CompanyDatabase>
{
    [Fact(DisplayName = "IT-COMPANY-003: The service seed creates the 24 starting industries, active, with the same identifiers on every machine")]
    public async Task IT_COMPANY_003_NewDatabaseHasTheIndustryCatalog()
    {
        await using var db = fixture.Open();
        var industries = await db.Industries.AsNoTracking().ToListAsync();

        Assert.Equal(24, industries.Count);
        Assert.All(industries, i => Assert.Equal(ActiveStatus.ACTIVE, i.Status));
        var it = Assert.Single(industries, i => i.Code == "IT_SOFTWARE");
        Assert.Equal("Công nghệ thông tin và phần mềm", it.Name);
        // PostgreSQL md5('bizconnect:industry:' || code)::uuid, as written by the service seed.
        var hash = MD5.HashData(Encoding.UTF8.GetBytes("bizconnect:industry:IT_SOFTWARE"));
        Assert.Equal(Guid.Parse(Convert.ToHexString(hash)), it.IndustryId);
    }
}
