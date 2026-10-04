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
        Status = status, CompanySize = "Descriptive", VerifiedAt = status == CompanyStatus.ACTIVE ? DateTimeOffset.UtcNow : null,
        CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
    };
    private static async Task<long> Version(BusinessApi api, string path, string token) => (await api.GetAsync<OwnerProfile>(path, token)).Company.Version;
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task OwnerProfile_Resources_ChildIdor_Archive_Defaults_AndLegalFields()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var company = Company("owner-tax"); var other = Company("other-tax");
        var industry = new Industry { IndustryId = Guid.NewGuid(), Code = "TEST", Name = "Fixture industry", Status = ActiveStatus.ACTIVE };
        var foreignContact = new CompanyContact { CompanyContactId = Guid.NewGuid(), CompanyId = other.CompanyId, ContactType = ContactType.PHONE,
            Value = "FOREIGN_PRIVATE", VisibilityLevel = VisibilityLevel.PRIVATE, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        await using (var db = database.OpenContext()) { db.AddRange(company, other, industry, foreignContact); await db.SaveChangesAsync(); }
        await using var api = new BusinessApi(database);
        var owner = api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: company.CompanyId);
        var path = "/api/companies/" + company.CompanyId;
        var updated = await api.SendAsync(HttpMethod.Put, path, new { version = 0, displayName = "Updated profile", companySize = new string('c', 100) }, owner, HttpStatusCode.OK);
        Assert.Contains(new string('c', 100), updated);
        await api.SendAsync(HttpMethod.Put, path, new { version = 0, displayName = "Stale" }, owner, HttpStatusCode.Conflict);
        foreach (var blocked in new[] { "taxId", "legalName", "status", "verifiedAt" })
        {
            var input = new Dictionary<string, object?> { ["version"] = 1, ["displayName"] = "Spoof", [blocked] = "evil" };
            await api.SendAsync(HttpMethod.Put, path, input, owner, HttpStatusCode.BadRequest);
        }
        await api.SendAsync(HttpMethod.Put, "/api/companies/" + other.CompanyId, new { version = 0, displayName = "Steal" }, owner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Put, path + "/contacts/" + foreignContact.CompanyContactId,
            new { version = 1, contactType = "PHONE", value = "stolen" }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, path + "/contacts/" + foreignContact.CompanyContactId, new { version = 1 }, owner, HttpStatusCode.NotFound);
        var contact = await api.PostAsync<CompanyContact>(path + "/contacts", new { version = 1, contactType = "EMAIL", value = "private@example.invalid" }, owner, HttpStatusCode.Created);
        Assert.Equal(VisibilityLevel.PRIVATE, contact.VisibilityLevel);
        Assert.Single((await api.GetAsync<OwnerProfile>(path, owner)).Contacts);
        var version = await Version(api, path, owner);
        var representativeAccount = Guid.NewGuid();
        var representative = await api.PostAsync<CompanyRepresentative>(path + "/representatives",
            new { version, accountId = representativeAccount, fullNameSnapshot = "Representative private", status = "ACTIVE" }, owner, HttpStatusCode.Created);
        Assert.Equal(representativeAccount, representative.AccountId);
        Assert.All(api.Iam.Calls, call => Assert.StartsWith("/api/accounts/me", call, StringComparison.Ordinal));
        await api.SendAsync(HttpMethod.Put, path + "/industries/" + Guid.NewGuid(), new { version = await Version(api, path, owner) }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, path + "/industries/" + industry.IndustryId, new { version = await Version(api, path, owner), isPrimary = true }, owner, HttpStatusCode.OK);
        Assert.Single((await api.GetAsync<OwnerProfile>(path, owner)).Industries);
        Assert.Single(await api.GetAsync<Industry[]>("/api/industries?search=Fixture", owner));
        await api.SendAsync(HttpMethod.Post, "/api/industries", new { code = "NO", name = "No admin API" }, owner, HttpStatusCode.MethodNotAllowed);
        var product = await api.PostAsync<ProductService>(path + "/products-services", new { version = await Version(api, path, owner), name = "Private product" }, owner, HttpStatusCode.Created);
        var capability = await api.PostAsync<CompanyCapability>(path + "/capabilities", new { version = await Version(api, path, owner), name = "Private capability", description = "Can do" }, owner, HttpStatusCode.Created);
        Assert.Equal(VisibilityLevel.PRIVATE, product.VisibilityLevel); Assert.Equal(VisibilityLevel.PRIVATE, capability.VisibilityLevel);
        await api.SendAsync(HttpMethod.Put, path + "/products-services/" + product.ProductServiceId, new { version = await Version(api, path, owner), name = "Updated product", categoryText = "Service" }, owner, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Put, path + "/capabilities/" + capability.CapabilityId, new { version = await Version(api, path, owner), name = "Updated capability", description = "Updated" }, owner, HttpStatusCode.OK);
        product = await api.PostAsync<ProductService>(path + "/products-services/" + product.ProductServiceId + "/archive", new { version = await Version(api, path, owner) }, owner);
        capability = await api.PostAsync<CompanyCapability>(path + "/capabilities/" + capability.CapabilityId + "/archive", new { version = await Version(api, path, owner) }, owner);
        Assert.Equal(ProfileItemStatus.ARCHIVED, product.Status); Assert.Equal(ProfileItemStatus.ARCHIVED, capability.Status);
        var market = await api.PostAsync<CompanyMarket>(path + "/markets", new { version = await Version(api, path, owner), marketType = "COUNTRY", marketCode = "TEST", marketName = "Test market" }, owner, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Post, path + "/markets", new { version = await Version(api, path, owner), marketType = "COUNTRY", marketCode = "TEST", marketName = "Duplicate" }, owner, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path + "/markets/" + market.CompanyMarketId, new { version = await Version(api, path, owner), marketType = "COUNTRY", marketCode = "TEST", marketName = "Updated market" }, owner, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Put, path + "/visibility-policies/CONTACT", new { version = await Version(api, path, owner), visibilityLevel = "PUBLIC" }, owner, HttpStatusCode.OK);
        var defaultContact = await api.PostAsync<CompanyContact>(path + "/contacts", new { version = await Version(api, path, owner), contactType = "PHONE", value = "default-public" }, owner, HttpStatusCode.Created);
        Assert.Equal(VisibilityLevel.PUBLIC, defaultContact.VisibilityLevel);
        Assert.Equal(VisibilityLevel.PRIVATE, (await api.GetAsync<OwnerProfile>(path, owner)).Contacts.Single(x => x.CompanyContactId == contact.CompanyContactId).VisibilityLevel);
        await api.SendAsync(HttpMethod.Delete, path + "/visibility-policies/CONTACT", new { version = await Version(api, path, owner) }, owner, HttpStatusCode.NoContent);
        var privateAgain = await api.PostAsync<CompanyContact>(path + "/contacts", new { version = await Version(api, path, owner), contactType = "PHONE", value = "default-private" }, owner, HttpStatusCode.Created);
        Assert.Equal(VisibilityLevel.PRIVATE, privateAgain.VisibilityLevel);
        await api.SendAsync(HttpMethod.Put, path + "/contacts/" + contact.CompanyContactId,
            new { version = await Version(api, path, owner), contactType = "PHONE", value = "updated-private" }, owner, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Put, path + "/representatives/" + representative.RepresentativeId,
            new { version = await Version(api, path, owner), accountId = representativeAccount, fullNameSnapshot = "Changed", status = "INACTIVE" }, owner, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Delete, path + "/markets/" + market.CompanyMarketId, new { version = await Version(api, path, owner) }, owner, HttpStatusCode.NoContent);
        await api.SendAsync(HttpMethod.Delete, path + "/representatives/" + representative.RepresentativeId, new { version = await Version(api, path, owner) }, owner, HttpStatusCode.NoContent);
        await api.SendAsync(HttpMethod.Delete, path + "/industries/" + industry.IndustryId, new { version = await Version(api, path, owner) }, owner, HttpStatusCode.NoContent);
        await api.SendAsync(HttpMethod.Delete, path + "/contacts/" + contact.CompanyContactId, new { version = await Version(api, path, owner) }, owner, HttpStatusCode.NoContent);
        var final = await api.GetAsync<OwnerProfile>(path, owner);
        Assert.Equal("owner-tax", final.Company.TaxId); Assert.Equal("Immutable legal", final.Company.LegalName);
        Assert.Equal("Updated profile", final.Company.DisplayName);
        Assert.Empty(final.Representatives); Assert.Empty(final.Industries); Assert.Empty(final.Markets);
        Assert.Single(final.ProductsServices); Assert.Single(final.Capabilities);
        await using var verify = database.OpenContext();
        Assert.Empty(await verify.Memberships.ToArrayAsync()); Assert.Empty(await verify.OutboxMessages.ToArrayAsync());
        Assert.Equal("Fixture industry", (await verify.Industries.SingleAsync()).Name);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task EveryNestedResource_ChecksAuthorizedCompany_AndCannotUseForeignChildIds()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var company = Company("idor-a"); var other = Company("idor-b");
        var contactId = Guid.NewGuid(); var representativeId = Guid.NewGuid(); var productId = Guid.NewGuid();
        var capabilityId = Guid.NewGuid(); var marketId = Guid.NewGuid(); var industryId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var db = database.OpenContext())
        {
            db.AddRange(company, other);
            db.Add(new CompanyContact { CompanyContactId = contactId, CompanyId = other.CompanyId, Value = "private", ContactType = ContactType.OTHER, VisibilityLevel = VisibilityLevel.PRIVATE, CreatedAt = now, UpdatedAt = now });
            db.Add(new CompanyRepresentative { RepresentativeId = representativeId, CompanyId = other.CompanyId, AccountId = Guid.NewGuid(), FullNameSnapshot = "private", Status = ActiveStatus.ACTIVE, CreatedAt = now });
            db.Add(new ProductService { ProductServiceId = productId, CompanyId = other.CompanyId, Name = "private", Status = ProfileItemStatus.ACTIVE, VisibilityLevel = VisibilityLevel.PRIVATE, CreatedAt = now, UpdatedAt = now });
            db.Add(new CompanyCapability { CapabilityId = capabilityId, CompanyId = other.CompanyId, Name = "private", Description = "private", Status = ProfileItemStatus.ACTIVE, VisibilityLevel = VisibilityLevel.PRIVATE, CreatedAt = now, UpdatedAt = now });
            db.Add(new CompanyMarket { CompanyMarketId = marketId, CompanyId = other.CompanyId, MarketType = MarketType.COUNTRY, MarketCode = "TEST", MarketName = "private" });
            db.Add(new Industry { IndustryId = industryId, Code = "IDOR", Name = "Fixture", Status = ActiveStatus.ACTIVE });
            db.Add(new CompanyIndustry { CompanyId = other.CompanyId, IndustryId = industryId });
            db.Add(new CompanyVisibilityPolicy { VisibilityPolicyId = Guid.NewGuid(), CompanyId = other.CompanyId, ResourceType = VisibilityResourceType.PROFILE, VisibilityLevel = VisibilityLevel.PRIVATE, UpdatedAt = now });
            await db.SaveChangesAsync();
        }
        await using var api = new BusinessApi(database);
        var owner = api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: company.CompanyId);
        var path = "/api/companies/" + company.CompanyId;
        await api.SendAsync(HttpMethod.Put, path + "/representatives/" + representativeId, new { version = 0, accountId = Guid.NewGuid(), fullNameSnapshot = "attack", status = "ACTIVE" }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, path + "/representatives/" + representativeId, new { version = 0 }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, path + "/products-services/" + productId, new { version = 0, name = "attack" }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, path + "/products-services/" + productId + "/archive", new { version = 0 }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, path + "/capabilities/" + capabilityId, new { version = 0, name = "attack", description = "attack" }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, path + "/capabilities/" + capabilityId + "/archive", new { version = 0 }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, path + "/markets/" + marketId, new { version = 0, marketType = "COUNTRY", marketCode = "TEST", marketName = "attack" }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, path + "/markets/" + marketId, new { version = 0 }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, path + "/industries/" + industryId, new { version = 0 }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, path + "/visibility-policies/PROFILE", new { version = 0 }, owner, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, "/api/companies/" + other.CompanyId + "/visibility-policies/PROFILE", new { version = 0, visibilityLevel = "PUBLIC" }, owner, HttpStatusCode.Forbidden);
        Assert.Equal(0, await Version(api, path, owner));
        await using var verify = database.OpenContext();
        Assert.Equal(ProfileItemStatus.ACTIVE, (await verify.ProductServices.SingleAsync()).Status);
        Assert.Equal(ProfileItemStatus.ACTIVE, (await verify.CompanyCapabilities.SingleAsync()).Status);
        Assert.Equal("private", (await verify.CompanyRepresentatives.SingleAsync()).FullNameSnapshot);
        Assert.Equal(0, (await verify.Companies.SingleAsync(x => x.CompanyId == other.CompanyId)).Version);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task PublicProjection_RequiresActivePublicPolicy_AndNeverLeaksRestrictedChildren()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var company = Company("public-tax"); var pending = Company("pending-tax", CompanyStatus.PENDING_VERIFICATION);
        await using (var db = database.OpenContext())
        {
            db.AddRange(company, pending);
            db.Add(new CompanyVisibilityPolicy { VisibilityPolicyId = Guid.NewGuid(), CompanyId = pending.CompanyId, ResourceType = VisibilityResourceType.PROFILE, VisibilityLevel = VisibilityLevel.PUBLIC, UpdatedAt = DateTimeOffset.UtcNow });
            foreach (var visibility in Enum.GetValues<VisibilityLevel>())
            {
                db.Add(new CompanyContact { CompanyContactId = Guid.NewGuid(), CompanyId = company.CompanyId, ContactType = ContactType.OTHER, Value = "contact-" + visibility, VisibilityLevel = visibility, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
                db.Add(new ProductService { ProductServiceId = Guid.NewGuid(), CompanyId = company.CompanyId, Name = "product-" + visibility, VisibilityLevel = visibility, Status = ProfileItemStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
                db.Add(new CompanyCapability { CapabilityId = Guid.NewGuid(), CompanyId = company.CompanyId, Name = "capability-" + visibility, Description = "fixture", VisibilityLevel = visibility, Status = ProfileItemStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            }
            db.Add(new ProductService { ProductServiceId = Guid.NewGuid(), CompanyId = company.CompanyId, Name = "ARCHIVED_SECRET", VisibilityLevel = VisibilityLevel.PUBLIC, Status = ProfileItemStatus.ARCHIVED, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            db.Add(new CompanyCapability { CapabilityId = Guid.NewGuid(), CompanyId = company.CompanyId, Name = "ARCHIVED_CAPABILITY_SECRET", Description = "private", VisibilityLevel = VisibilityLevel.PUBLIC, Status = ProfileItemStatus.ARCHIVED, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            db.Add(new CompanyRepresentative { RepresentativeId = Guid.NewGuid(), CompanyId = company.CompanyId, AccountId = Guid.NewGuid(), FullNameSnapshot = "REPRESENTATIVE_SECRET", Status = ActiveStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await using var api = new BusinessApi(database);
        var owner = api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: company.CompanyId);
        var path = "/api/companies/" + company.CompanyId;
        await api.SendAsync(HttpMethod.Get, path + "/public-profile", null, null, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, path + "/visibility-policies/PROFILE", new { version = 0, visibilityLevel = "PRIVATE" }, owner, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Get, path + "/public-profile?isMember=true&connected=true", null, null, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, path + "/visibility-policies/PROFILE", new { version = 1, visibilityLevel = "PUBLIC" }, owner, HttpStatusCode.OK);
        var body = await api.SendAsync(HttpMethod.Get, path + "/public-profile", null, null, HttpStatusCode.OK);
        var publicView = JsonSerializer.Deserialize<PublicProfile>(body, BusinessApi.Json)!;
        Assert.Single(publicView.Contacts); Assert.Single(publicView.ProductsServices); Assert.Single(publicView.Capabilities);
        foreach (var marker in new[] { "PRIVATE", "ASSOCIATION_MEMBERS", "CONNECTED_ONLY", "REPRESENTATIVE_SECRET", "ARCHIVED_SECRET", "ARCHIVED_CAPABILITY_SECRET", "taxId", "legalName", "applicantAccountId", "documents", "outbox" })
            Assert.DoesNotContain(marker, body, StringComparison.OrdinalIgnoreCase);
        await api.SendAsync(HttpMethod.Get, "/api/companies/" + pending.CompanyId + "/public-profile", null, null, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Delete, path + "/visibility-policies/PROFILE", new { version = 2 }, owner, HttpStatusCode.NoContent);
        await api.SendAsync(HttpMethod.Get, path + "/public-profile", null, null, HttpStatusCode.NotFound);
    }
}
