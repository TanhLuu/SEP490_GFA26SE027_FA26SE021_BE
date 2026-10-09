using System.Net;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;
namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class DiscoveryQueryTests(PostgreSqlFixture fixture)
{
    private static RegistrationInput Input(string tax, string name) => new() { TaxId = tax, LegalName = name + " legal", DisplayName = name };
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task SelfRegistrations_AndAssociationCompanyLookup_AreScopedAndFiltered()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var api = new BusinessApi(database);
        var tenant = Guid.NewGuid();
        var applicant = api.Iam.Add(Guid.NewGuid()); var other = api.Iam.Add(Guid.NewGuid());
        var unverified = api.Iam.Add(Guid.NewGuid(), verified: false);
        var admin = api.Iam.Add(Guid.NewGuid(), role: "SUPER_ADMIN");
        var aa = api.Iam.Add(Guid.NewGuid(), role: "ASSOCIATION_ADMIN", tenantId: tenant);
        var foreignAa = api.Iam.Add(Guid.NewGuid(), role: "ASSOCIATION_ADMIN", tenantId: Guid.NewGuid());
        var pending = await api.PostAsync<RegistrationView>("/api/business-registrations", Input("disc-tax-1", "Lookup Pending Co"), applicant, HttpStatusCode.Created);
        var approved = await api.PostAsync<RegistrationView>("/api/business-registrations", Input("disc-tax-2", "Lookup Active Co"), applicant, HttpStatusCode.Created);
        await api.PostAsync<RegistrationView>("/api/business-registrations", Input("disc-tax-3", "Other Applicant Co"), other, HttpStatusCode.Created);

        // P1-1: self-only list, derived from the authenticated account; no selector, no foreign rows.
        var mine = await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine", applicant);
        Assert.Equal(2, mine.Total);
        var first = await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine?page=1&pageSize=1", applicant);
        var second = await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine?page=2&pageSize=1", applicant);
        Assert.Equal(2, first.Total); Assert.Equal(2, second.Total);
        Assert.NotEqual(Assert.Single(first.Items).RegistrationId, Assert.Single(second.Items).RegistrationId);
        Assert.Empty((await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine?page=3&pageSize=1", applicant)).Items);
        var ignoredSelector = await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine?accountId=" + Guid.NewGuid(), applicant);
        Assert.Equal(2, ignoredSelector.Total);
        await api.SendAsync(HttpMethod.Get, "/api/business-registrations/mine?page=0", null, applicant, HttpStatusCode.BadRequest);
        Assert.Equal(new[] { approved.Registration.RegistrationId, pending.Registration.RegistrationId }.Order(),
            mine.Items.Select(x => x.RegistrationId).Order());
        Assert.All(mine.Items, x => Assert.Equal(BusinessRegistrationStatus.DRAFT, x.Status));
        Assert.Contains(mine.Items, x => x.DisplayName == "Lookup Pending Co" && x.TaxId == "disc-tax-1");
        var theirs = await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine", other);
        Assert.Equal("Other Applicant Co", Assert.Single(theirs.Items).DisplayName);
        var drafts = await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine?status=SUBMITTED", applicant);
        Assert.Empty(drafts.Items);
        await api.SendAsync(HttpMethod.Get, "/api/business-registrations/mine", null, unverified, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, "/api/business-registrations/mine", null, null, HttpStatusCode.Unauthorized);

        // Approve one company through the existing lifecycle so it becomes ACTIVE.
        var path = "/api/business-registrations/" + approved.Registration.RegistrationId;
        var adminPath = "/api/admin/business-registrations/" + approved.Registration.RegistrationId;
        approved = await api.LegalAsync(approved, applicant);
        var view = await api.PostAsync<RegistrationView>(path + "/submit", new { version = approved.Registration.Version }, applicant);
        view = await api.PostAsync<RegistrationView>(adminPath + "/start-review", new { version = view.Registration.Version }, admin);
        view = await api.PostAsync<RegistrationView>(adminPath + "/approve", new { version = view.Registration.Version }, admin);
        Assert.Equal(CompanyStatus.ACTIVE, view.Company.Status);
        mine = await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine", applicant);
        Assert.Contains(mine.Items, x => x.RegistrationId == approved.Registration.RegistrationId && x.Status == BusinessRegistrationStatus.APPROVED);
        Assert.Equal(approved.Registration.RegistrationId, Assert.Single((await api.GetAsync<MyRegistrationPage>("/api/business-registrations/mine?status=APPROVED", applicant)).Items).RegistrationId);

        // P1-2: AA lookup returns ACTIVE companies only, display identity only, and requires a search term.
        var lookup = "/api/association/tenants/" + tenant + "/company-lookup";
        api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: view.Company.CompanyId);
        var found = await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup + "?search=Lookup", aa);
        var item = Assert.Single(found.Items);
        Assert.Equal(view.Company.CompanyId, item.CompanyId); Assert.Equal("Lookup Active Co", item.DisplayName);
        var byTax = await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup + "?search=disc-tax-2", aa);
        Assert.Empty(byTax.Items);
        Assert.Empty((await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup + "?search=disc-tax-1", aa)).Items);
        await api.SendAsync(HttpMethod.Get, lookup + "?search=L", null, aa, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Get, lookup, null, aa, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Get, lookup + "?search=Lookup&pageSize=21", null, aa, HttpStatusCode.BadRequest);
        await api.SendAsync(HttpMethod.Get, lookup + "?search=Lookup", null, foreignAa, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, lookup + "?search=Lookup", null, applicant, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, lookup + "?search=Lookup", null, admin, HttpStatusCode.Forbidden);
        var raw = await api.SendAsync(HttpMethod.Get, lookup + "?search=Lookup", null, aa, HttpStatusCode.OK);
        Assert.DoesNotContain("disc-tax", raw); Assert.DoesNotContain("legal", raw);
        var extra = await api.PostAsync<RegistrationView>("/api/business-registrations", Input("disc-tax-4", "Lookup Zeta Co"), other, HttpStatusCode.Created);
        var extraPath = "/api/business-registrations/" + extra.Registration.RegistrationId;
        var extraAdminPath = "/api/admin/business-registrations/" + extra.Registration.RegistrationId;
        extra = await api.LegalAsync(extra, other);
        extra = await api.PostAsync<RegistrationView>(extraPath + "/submit", new { version = extra.Registration.Version }, other);
        extra = await api.PostAsync<RegistrationView>(extraAdminPath + "/start-review", new { version = extra.Registration.Version }, admin);
        extra = await api.PostAsync<RegistrationView>(extraAdminPath + "/approve", new { version = extra.Registration.Version }, admin);
        api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: extra.Company.CompanyId);
        var lookupFirst = await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup + "?search=LOOKUP&page=1&pageSize=1", aa);
        var lookupSecond = await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup + "?search=LOOKUP&page=2&pageSize=1", aa);
        Assert.Equal(2, lookupFirst.Total); Assert.Equal(2, lookupSecond.Total);
        Assert.Equal(view.Company.CompanyId, Assert.Single(lookupFirst.Items).CompanyId);
        Assert.Equal(extra.Company.CompanyId, Assert.Single(lookupSecond.Items).CompanyId);
        Assert.Empty((await api.GetAsync<MembershipPage<CompanyLookupItem>>(lookup + "?search=LOOKUP&page=3&pageSize=1", aa)).Items);
    }
}
