using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

/// <summary>A new database already holds the starting industry catalog after its migrations.</summary>
public sealed class IndustryCatalogSeedTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-COMPANY-006: Migrations create the 24 starting industries, active, with the same identifiers on every machine")]
    public async Task IT_COMPANY_006_NewDatabaseHasTheIndustryCatalog()
    {
        await using var db = fixture.Open();
        var industries = await db.Industries.AsNoTracking().Where(i => !i.Code.StartsWith("R5")).ToListAsync();

        Assert.Equal(24, industries.Count);
        Assert.All(industries, i => Assert.Equal(ActiveStatus.ACTIVE, i.Status));
        var it = Assert.Single(industries, i => i.Code == "IT_SOFTWARE");
        Assert.Equal("Công nghệ thông tin và phần mềm", it.Name);
        // PostgreSQL md5('bizconnect:industry:' || code)::uuid, as written by the migration.
        var hash = MD5.HashData(Encoding.UTF8.GetBytes("bizconnect:industry:IT_SOFTWARE"));
        Assert.Equal(Guid.Parse(Convert.ToHexString(hash)), it.IndustryId);
    }
}
