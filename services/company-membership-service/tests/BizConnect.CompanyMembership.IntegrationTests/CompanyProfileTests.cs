using System.Net;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class CompanyProfileTests(PostgreSqlFixture fixture)
{
    private static Company Company(string tax, CompanyStatus status = CompanyStatus.ACTIVE) => new()
    {
        CompanyId = Guid.NewGuid(), TaxId = tax, LegalName = "Immutable legal", DisplayName = "Original",
        Status = status, VerifiedAt = status == CompanyStatus.ACTIVE ? DateTimeOffset.UtcNow : null,
        CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };
    private static async Task<long> Version(BusinessApi api, string path, string token) => (await api.GetAsync<OwnerProfile>(path, token)).Company.Version;
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task OwnerProfile_FlatContacts_Industries_Version_AndLegalFields()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var company = Company("owner-tax"); var other = Company("other-tax");
        var industry = new Industry { IndustryId = Guid.NewGuid(), Code = "TEST", Name = "Fixture industry", Status = ActiveStatus.ACTIVE };
        await using (var db = database.OpenContext()) { db.AddRange(company, other, industry); await db.SaveChangesAsync(); }
        await using var api = new BusinessApi(database);
        var owner = api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: company.CompanyId);
        var path = "/api/companies/" + company.CompanyId;
        var updated = await api.SendAsync(HttpMethod.Put, path, new { version = 0, description = new string('c', 100) }, owner, HttpStatusCode.OK);
        Assert.Contains(new string('c', 100), updated);
        await api.SendAsync(HttpMethod.Put, path, new { description = "Business introduction", version = 0 }, owner, HttpStatusCode.Conflict);
        // Verified values change only through a verification case: the profile endpoint rejects them like system fields.
        foreach (var blocked in new[] { "taxId", "legalName", "displayName", "email", "phone", "address", "foundedDate", "status", "verifiedAt" })
        {
            var input = new Dictionary<string, object?> { ["version"] = 1, ["description"] = "Spoof description", [blocked] = "evil" };
            await api.SendAsync(HttpMethod.Put, path, input, owner, HttpStatusCode.BadRequest);
        }
        await api.SendAsync(HttpMethod.Put, "/api/companies/" + other.CompanyId, new { description = "Business introduction", version = 0 }, owner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Put, path + "/industries/" + Guid.NewGuid(), new { version = await Version(api, path, owner) }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, path + "/industries/" + industry.IndustryId, new { version = await Version(api, path, owner) }, owner, HttpStatusCode.OK);
        Assert.Single((await api.GetAsync<OwnerProfile>(path, owner)).Industries);
        Assert.Single(await api.GetAsync<Industry[]>("/api/industries?search=Fixture", owner));
        // The catalog is written only through the SA API (api/admin/industries); the public route has no write endpoint.
        await api.SendAsync(HttpMethod.Post, "/api/industries", new { code = "NO", name = "No admin API" }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, path + "/industries/" + industry.IndustryId, new { version = await Version(api, path, owner) }, owner, HttpStatusCode.NoContent);
        var final = await api.GetAsync<OwnerProfile>(path, owner);
        Assert.Equal("owner-tax", final.Company.TaxId); Assert.Equal("Immutable legal", final.Company.LegalName);
        // Only the free values changed; the display name and contacts change only through an approved verification case.
        Assert.Equal("Original", final.Company.DisplayName); Assert.Equal(new string('c', 100), final.Company.Description);
        Assert.Empty(final.Industries);
        Assert.Null(final.Company.Email); Assert.Null(final.Company.Phone); Assert.Null(final.Company.Address);
        await using var verify = database.OpenContext();
        Assert.Empty(await verify.Memberships.ToArrayAsync()); Assert.Empty(await verify.OutboxMessages.ToArrayAsync());
        Assert.Equal("Fixture industry", (await verify.Industries.SingleAsync()).Name);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task EveryNestedResource_ChecksAuthorizedCompany_AndCannotUseForeignChildIds()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var company = Company("idor-a"); var other = Company("idor-b");
        var industryId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var db = database.OpenContext())
        {
            db.AddRange(company, other);
            db.Add(new Industry { IndustryId = industryId, Code = "IDOR", Name = "Fixture", Status = ActiveStatus.ACTIVE });
            db.Add(new CompanyIndustry { CompanyId = other.CompanyId, IndustryId = industryId });
            await db.SaveChangesAsync();
        }
        await using var api = new BusinessApi(database);
        var owner = api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: company.CompanyId);
        var path = "/api/companies/" + company.CompanyId;
        await api.SendAsync(HttpMethod.Delete, path + "/industries/" + industryId, new { version = 0 }, owner, HttpStatusCode.NotFound);
        Assert.Equal(0, await Version(api, path, owner));
        await using var verify = database.OpenContext();
        Assert.Equal(0, (await verify.Companies.SingleAsync(x => x.CompanyId == other.CompanyId)).Version);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task PublicProjection_OnlyActiveIdentityAndIndustries_NoPrivateCompanyFields()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var company = Company("public-tax"); var pending = Company("pending-tax", CompanyStatus.PENDING_VERIFICATION);
        company.Email = "private@example.test"; company.Phone = "0901234567"; company.Address = "PRIVATE_ADDRESS";
        await using (var db = database.OpenContext()) { db.AddRange(company, pending); await db.SaveChangesAsync(); }
        await using var api = new BusinessApi(database);
        var body = await api.SendAsync(HttpMethod.Get, "/api/companies/" + company.CompanyId + "/public-profile", null, null, HttpStatusCode.OK);
        var publicView = JsonSerializer.Deserialize<PublicProfile>(body, BusinessApi.Json)!;
        Assert.Equal(company.DisplayName, publicView.Company.DisplayName);
        foreach (var marker in new[] { "private@example.test", "0901234567", "PRIVATE_ADDRESS", "taxId", "legalName", "applicantAccountId", "documents", "email", "phone", "address" })
            Assert.DoesNotContain(marker, body, StringComparison.OrdinalIgnoreCase);
        await api.SendAsync(HttpMethod.Get, "/api/companies/" + pending.CompanyId + "/public-profile", null, null, HttpStatusCode.NotFound);
        await using var verify = database.OpenContext();
        (await verify.Companies.SingleAsync(x => x.CompanyId == company.CompanyId)).Status = CompanyStatus.SUSPENDED;
        await verify.SaveChangesAsync();
        await api.SendAsync(HttpMethod.Get, "/api/companies/" + company.CompanyId + "/public-profile", null, null, HttpStatusCode.NotFound);
    }
}
