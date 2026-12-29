using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.IntegrationTests.Common;
using BizConnect.CompanyMembership.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Features.Memberships;

[Trait("Flow", "MF02")]
public sealed class MembershipJourneyTests(PostgreSqlFixture fixture) : MembershipJourneyTestBase(fixture)
{
    [Fact]
    public async Task ApprovedCompany_BecomesAnActiveMemberOnceItsFeeIsPaid()
    {
        var tenant = await TenantAsync();
        var company = await SeedVerifiedCompanyAsync();
        var (package, version) = await SeedPackageAsync(tenant);

        var membership = await JoinAsync(tenant, company);
        Assert.Equal(MembershipStatus.PENDING_FEE, (await MembershipAsync(tenant, membership)).Status);

        var purchase = await BuyAsync(company, membership, "", new { packageVersionId = version.PackageVersionId, clientRequestId = Guid.NewGuid() });
        Assert.Equal(MembershipStatus.PENDING_FEE, (await MembershipAsync(tenant, membership)).Status);

        var payment = await PayAsync(purchase);
        await DeliverAsync(payment);

        var member = await MembershipAsync(tenant, membership);
        Assert.Equal((MembershipStatus.ACTIVE, (Guid?)package.PackageId), (member.Status, member.PackageId));
        Assert.True(member.EndsAt > DateTimeOffset.UtcNow.AddMonths(11));
        Assert.Equal(PackageSubscriptionStatus.PAID, Assert.Single(await TermsAsync(tenant, membership)).Status);
    }

    [Fact]
    public async Task RefusedApplication_KeepsTheReasonAndCreatesNoMember()
    {
        var tenant = await TenantAsync();
        var company = await SeedVerifiedCompanyAsync();
        var application = await SeedApplicationAsync(tenant, company);
        AsAdmin(tenant);
        await PostAsync($"/api/association/tenants/{tenant}/membership-applications/{application.ApplicationId}/reject",
            new { version = application.Version, reason = "Ngành nghề không phù hợp với hiệp hội" });

        var saved = await ReadAsync(tenant, db => db.MembershipApplications.AsNoTracking().SingleAsync());
        Assert.Equal((MembershipApplicationStatus.REJECTED, "Ngành nghề không phù hợp với hiệp hội"), (saved.Status, saved.DecisionReason));
        Assert.Empty(await ReadAsync(tenant, db => db.Memberships.ToListAsync()));
    }

    [Fact]
    public async Task InvitedCompany_AppliesByAcceptingTheInvitation()
    {
        var tenant = await TenantAsync();
        var company = await SeedVerifiedCompanyAsync();
        AsAdmin(tenant);
        var invitation = (await PostAsync($"/api/association/tenants/{tenant}/membership-invitations", new { companyId = company, clientRequestId = Guid.NewGuid() }))
            .GetProperty("invitation").GetProperty("invitationId").GetGuid();

        AsOwner(company);
        await PostAsync($"/api/companies/{company}/membership-invitations/{invitation}/accept");

        Assert.Equal((MembershipApplicationStatus.SUBMITTED, company), await ReadAsync(tenant, db => db.MembershipApplications
            .Select(x => new ValueTuple<MembershipApplicationStatus, Guid>(x.Status, x.CompanyId)).SingleAsync()));
        Assert.Equal(MembershipInvitationStatus.ACCEPTED, await ReadAsync(tenant, db => db.MembershipInvitations.Select(x => x.Status).SingleAsync()));
    }

    [Fact]
    public async Task SuspendedMember_CannotBuy_AndComesBackWithItsPaidTerm()
    {
        var tenant = await TenantAsync();
        var (company, membership, version) = await ActiveMemberAsync(tenant);
        var endsAt = (await MembershipAsync(tenant, membership)).EndsAt;
        var route = $"/api/association/tenants/{tenant}/memberships/{membership}";

        AsAdmin(tenant);
        var suspended = await PostAsync(route + "/suspend", new { version = (await MembershipAsync(tenant, membership)).Version, reason = "Vi phạm quy chế hiệp hội" });
        Assert.Equal("SUSPENDED", suspended.GetProperty("status").GetString());
        AsOwner(company);
        using (var refused = await Client.PostAsJsonAsync($"/api/companies/{company}/memberships/{membership}/package-subscriptions",
            new { packageVersionId = version, clientRequestId = Guid.NewGuid() }))
            await AssertErrorAsync(refused, HttpStatusCode.Conflict, "MEMBERSHIP_PURCHASE_NOT_ALLOWED");

        AsAdmin(tenant);
        await PostAsync(route + "/restore", new { version = suspended.GetProperty("version").GetInt64() });
        var member = await MembershipAsync(tenant, membership);
        Assert.Equal((MembershipStatus.ACTIVE, endsAt), (member.Status, member.EndsAt));
    }

    [Fact]
    public async Task RenewedPlan_StartsWhenTheCurrentTermEnds()
    {
        var tenant = await TenantAsync();
        var (company, membership, version) = await ActiveMemberAsync(tenant);
        var current = Assert.Single(await TermsAsync(tenant, membership));

        AsOwner(company);
        var preview = await Client.GetFromJsonAsync<JsonElement>($"/api/companies/{company}/memberships/{membership}/package-subscriptions/renewal-preview");
        Assert.Equal(current.SubscriptionId, preview.GetProperty("subscriptionId").GetGuid());
        await PayAsync(await BuyAsync(company, membership, "/renew",
            new { expectedPackageVersionId = version, expectedSubscriptionId = current.SubscriptionId, clientRequestId = Guid.NewGuid() }));

        var terms = await TermsAsync(tenant, membership);
        Assert.Equal(2, terms.Count);
        Assert.All(terms, term => Assert.Equal(PackageSubscriptionStatus.PAID, term.Status));
        Assert.Equal(terms[0].EndsAt, terms[1].StartsAt);
    }

    [Fact]
    public async Task ChangedPlan_ReplacesTheCurrentTermAfterPayment_AndNeedsTheOwnerToAcceptTheLoss()
    {
        var tenant = await TenantAsync();
        var (company, membership, _) = await ActiveMemberAsync(tenant);
        var (better, version) = await SeedPackageAsync(tenant, 900_000m);
        var change = $"/api/companies/{company}/memberships/{membership}/package-subscriptions/change-plan";

        AsOwner(company);
        using (var refused = await Client.PostAsJsonAsync(change, new { packageVersionId = version.PackageVersionId, clientRequestId = Guid.NewGuid() }))
            await AssertErrorAsync(refused, HttpStatusCode.BadRequest, "REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED");

        await PayAsync(await BuyAsync(company, membership, "/change-plan",
            new { packageVersionId = version.PackageVersionId, clientRequestId = Guid.NewGuid(), acceptRemainingTimeLoss = true }));

        Assert.Equal(better.PackageId, (await MembershipAsync(tenant, membership)).PackageId);
        var terms = await TermsAsync(tenant, membership);
        Assert.NotNull(terms[0].ReplacedAt);
        Assert.Null(terms[1].ReplacedAt);
    }

    private async Task<Guid> TenantAsync()
    {
        var tenant = Guid.NewGuid();
        await ProvisionTenantAsync(tenant);
        return tenant;
    }

    private async Task<(Guid Company, Guid Membership, Guid PackageVersion)> ActiveMemberAsync(Guid tenant)
    {
        var company = await SeedVerifiedCompanyAsync();
        var (_, version) = await SeedPackageAsync(tenant);
        var membership = await JoinAsync(tenant, company);
        await PayAsync(await BuyAsync(company, membership, "", new { packageVersionId = version.PackageVersionId, clientRequestId = Guid.NewGuid() }));
        return (company, membership, version.PackageVersionId);
    }
}
