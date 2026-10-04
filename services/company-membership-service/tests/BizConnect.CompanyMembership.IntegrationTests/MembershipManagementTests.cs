using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class MembershipManagementTests(PostgreSqlFixture fixture)
{
    private static async Task<(MembershipScenario S, Membership M)> Seed(TestDatabase db, BusinessApi api, MembershipStatus status = MembershipStatus.ACTIVE)
    {
        var s = new MembershipScenario(); await s.SeedAsync(db, api); var tier = await s.TierAsync(api);
        var now = DateTimeOffset.UtcNow;
        var member = new Membership { MembershipId = Guid.NewGuid(), CompanyId = s.Company.CompanyId, TenantId = s.Tenant, TierId = tier.TierId,
            SourceType = MembershipSourceType.APPLICATION, Status = status, CreatedAt = now, UpdatedAt = now,
            StartsAt = status == MembershipStatus.PENDING_FEE ? null : now.AddDays(-3), ActivatedAt = status == MembershipStatus.PENDING_FEE ? null : now.AddDays(-3) };
        await using var context = db.OpenContext(); context.Add(member); await context.SaveChangesAsync(); return (s, member);
    }
    private static string Member(MembershipScenario s, Membership m) => s.Catalog + "/memberships/" + m.MembershipId;
    private static string Owner(MembershipScenario s, Membership m) => $"/api/companies/{s.Company.CompanyId}/memberships/{m.MembershipId}";
    private static async Task<long> Version(BusinessApi api, MembershipScenario s, Membership m) => (await api.GetAsync<Membership>(Member(s, m), s.Admin)).Version;
    private static async Task SetState(TestDatabase db, Guid id, MembershipStatus status, DateTimeOffset? ends = null)
    { await using var context = db.OpenContext(); var m = await context.Memberships.SingleAsync(x => x.MembershipId == id); m.Status = status; m.EndsAt = ends; await context.SaveChangesAsync(); }
    private static async Task<MembershipChangeRequest> Change(BusinessApi api, MembershipScenario s, Membership m, string type, Guid? tier = null) =>
        await api.PostAsync<MembershipChangeRequest>(Owner(s, m) + "/change-requests", new { version = await Version(api, s, m), requestType = type, requestedTierId = tier, reason = "Owner request" }, s.Owner, HttpStatusCode.Created);
    private static async Task<MembershipChangeRequest> Review(BusinessApi api, MembershipScenario s, Membership m, MembershipChangeRequest r, bool approve = true) =>
        await api.PostAsync<MembershipChangeRequest>(Member(s, m) + $"/change-requests/{r.ChangeRequestId}/" + (approve ? "approve" : "reject"), new { version = await Version(api, s, m), reason = "Reviewed by association" }, s.Admin);

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Lifecycle_ExplicitVersionedActions_ExpiryTerm_ReactivationLeaveAndImmutableHistory()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api);
        var path = Member(s, m); var invoice = Guid.NewGuid();
        await using (var context = db.OpenContext()) { var row = await context.Memberships.SingleAsync(); row.BillingInvoiceId = invoice; await context.SaveChangesAsync(); }
        await api.SendAsync(HttpMethod.Post, path + "/expire", new { version = await Version(api, s, m), reason = "Term review" }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, path + "/suspend", new { version = await Version(api, s, m), reason = " " }, s.Admin, HttpStatusCode.BadRequest);
        var suspended = await api.PostAsync<Membership>(path + "/suspend", new { version = await Version(api, s, m), reason = "Eligibility" }, s.Admin);
        Assert.Equal(MembershipStatus.SUSPENDED, suspended.Status); Assert.Equal(invoice, suspended.BillingInvoiceId);
        await api.SendAsync(HttpMethod.Post, path + "/cancel", new { version = suspended.Version - 1, reason = "Stale" }, s.Admin, HttpStatusCode.Conflict);
        var reactivate = await Change(api, s, m, "REACTIVATE"); Assert.Equal(MembershipChangeRequestStatus.APPROVED, (await Review(api, s, m, reactivate)).Status);
        var active = await api.GetAsync<Membership>(path, s.Admin); Assert.Equal(MembershipStatus.ACTIVE, active.Status); Assert.Equal(suspended.ActivatedAt, active.ActivatedAt);
        await SetState(db, m.MembershipId, MembershipStatus.ACTIVE, DateTimeOffset.UtcNow.AddSeconds(-1));
        Assert.Equal(MembershipStatus.EXPIRED, (await api.PostAsync<Membership>(path + "/expire", new { version = await Version(api, s, m), reason = "Actual term elapsed" }, s.Admin)).Status);
        await Review(api, s, m, await Change(api, s, m, "REACTIVATE"));
        await Review(api, s, m, await Change(api, s, m, "LEAVE_ASSOCIATION"));
        Assert.Equal(MembershipStatus.CANCELLED, (await api.GetAsync<Membership>(path, s.Admin)).Status);
        await api.SendAsync(HttpMethod.Post, Owner(s, m) + "/change-requests", new { version = await Version(api, s, m), requestType = "REACTIVATE", reason = "Invalid" }, s.Owner, HttpStatusCode.Conflict);
        var history = await api.GetAsync<MembershipHistory[]>(path + "/history", s.Admin);
        Assert.Equal(new[] { "SUSPENDED", "REACTIVATED", "EXPIRED", "REACTIVATED", "CANCELLED" }, history.Select(x => x.EventType));
        Assert.All(history, x => { Assert.Equal(s.ReviewerId, x.ChangedByAccountId); Assert.False(string.IsNullOrWhiteSpace(x.Reason)); });
        Assert.Equal(invoice, (await api.GetAsync<Membership>(path, s.Admin)).BillingInvoiceId);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ChangeRequests_TenantOwnerRoleAndStateIsolation_RejectCancelAndDuplicateProtection()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api);
        var r = await Change(api, s, m, "LEAVE_ASSOCIATION"); var path = Member(s, m) + $"/change-requests/{r.ChangeRequestId}/approve";
        foreach (var identity in new[] { s.Owner, s.OtherAdmin, s.SuperAdmin, s.Custom, s.UnitStaff })
            await api.SendAsync(HttpMethod.Post, path, new { version = await Version(api, s, m), reason = "Denied" }, identity, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, path, new { version = await Version(api, s, m), reason = "Denied" }, null, HttpStatusCode.Unauthorized);
        await api.SendAsync(HttpMethod.Get, Owner(s, m) + "/change-requests", null, s.OtherOwner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, Owner(s, m) + "/change-requests", new { version = await Version(api, s, m), requestType = "LEAVE_ASSOCIATION", reason = "Duplicate" }, s.Owner, HttpStatusCode.Conflict);
        Assert.Equal(r.ChangeRequestId, (await api.GetAsync<MembershipChangeRequest>(Owner(s, m) + $"/change-requests/{r.ChangeRequestId}", s.Owner)).ChangeRequestId);
        Assert.Equal(1, (await api.GetAsync<MembershipPage<MembershipChangeRequest>>(Member(s, m) + "/change-requests", s.Admin)).Total);
        Assert.Equal(MembershipChangeRequestStatus.REJECTED, (await Review(api, s, m, r, false)).Status);
        r = await Change(api, s, m, "LEAVE_ASSOCIATION");
        Assert.Equal(MembershipChangeRequestStatus.CANCELLED, (await api.PostAsync<MembershipChangeRequest>(Owner(s, m) + $"/change-requests/{r.ChangeRequestId}/cancel", new { version = await Version(api, s, m) }, s.Owner)).Status);
        foreach (var state in new[] { MembershipStatus.PENDING_FEE, MembershipStatus.CANCELLED })
        {
            await SetState(db, m.MembershipId, state);
            await api.SendAsync(HttpMethod.Post, Owner(s, m) + "/change-requests", new { version = await Version(api, s, m), requestType = "REACTIVATE", reason = "Invalid" }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Post, Member(s, m) + "/cancel", new { version = await Version(api, s, m), reason = "Invalid" }, s.Admin, HttpStatusCode.Conflict);
        }
        Assert.Equal(2, await db.ScalarAsync<long>("SELECT count(*) FROM \"MembershipChangeRequest\""));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task TierChanges_FreeAdministrativeUpgradeDowngrade_PaidOrAmbiguousPolicyStaysPending()
    {
        await using var db = await fixture.CreateDatabaseAsync(); using var handler = new ControlledBilling { RuleCount = 0 }; using var billing = handler.Client();
        await using var api = new BusinessApi(db, billing: billing); var (s, m) = await Seed(db, api); var target = await s.TierAsync(api, "UPGRADED");
        var foreign = await s.TierAsync(api, "FOREIGN", true);
        foreach (var tier in new[] { m.TierId, foreign.TierId })
            await api.SendAsync(HttpMethod.Post, Owner(s, m) + "/change-requests", new { version = await Version(api, s, m), requestType = "UPGRADE_TIER", requestedTierId = tier, reason = "Invalid tier" }, s.Owner, tier == m.TierId ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound);
        var request = await Change(api, s, m, "UPGRADE_TIER", target.TierId);
        foreach (var count in new[] { 1, 2 })
        {
            handler.RuleCount = count;
            var error = await api.SendAsync(HttpMethod.Post, Member(s, m) + $"/change-requests/{request.ChangeRequestId}/approve", new { version = await Version(api, s, m), reason = "Financial review" }, s.Admin, HttpStatusCode.Conflict);
            Assert.Contains(count == 1 ? "FINANCIAL_RECALCULATION_CONTRACT_DEFERRED" : "BILLING_POLICY_AMBIGUOUS", error);
            Assert.Equal(MembershipChangeRequestStatus.PENDING, (await api.GetAsync<MembershipChangeRequest>(Owner(s, m) + $"/change-requests/{request.ChangeRequestId}", s.Owner)).Status);
            Assert.Equal(m.TierId, (await api.GetAsync<Membership>(Member(s, m), s.Admin)).TierId);
        }
        handler.RuleCount = 0; await Review(api, s, m, request);
        await Review(api, s, m, await Change(api, s, m, "DOWNGRADE_TIER", m.TierId));
        var history = await api.GetAsync<MembershipHistory[]>(Member(s, m) + "/history", s.Admin);
        Assert.Equal(2, history.Length); Assert.All(history, x => Assert.Equal("TIER_CHANGED", x.EventType));
        Assert.Equal(m.TierId, history[0].FromTierId); Assert.Equal(target.TierId, history[0].ToTierId); Assert.Empty(handler.Requests);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Contacts_AtomicPrimarySwitch_ParentVersion_TenantOwnerReadAndGlobalDataPreserved()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api); var path = Member(s, m) + "/contacts";
        await using (var context = db.OpenContext()) { context.Add(new CompanyContact { CompanyContactId = Guid.NewGuid(), CompanyId = s.Company.CompanyId, ContactType = ContactType.EMAIL,
            Value = "global@example.test", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow }); await context.SaveChangesAsync(); }
        var first = await api.PostAsync<MembershipContact>(path, new { version = await Version(api, s, m), fullName = "First", email = "first@example.test", isPrimary = true }, s.Admin, HttpStatusCode.Created);
        var second = await api.PostAsync<MembershipContact>(path, new { version = await Version(api, s, m), fullName = "Second", isPrimary = true }, s.Admin, HttpStatusCode.Created);
        var contacts = await api.GetAsync<MembershipContact[]>(Owner(s, m) + "/contacts", s.Owner); Assert.Equal(2, contacts.Length); Assert.Equal(second.MembershipContactId, Assert.Single(contacts, x => x.IsPrimary).MembershipContactId);
        await api.SendAsync(HttpMethod.Put, path + "/" + first.MembershipContactId, new { version = 0, fullName = "Stale" }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path + "/" + first.MembershipContactId, new { version = await Version(api, s, m), fullName = "Updated", isPrimary = true }, s.Admin, HttpStatusCode.OK);
        await api.SendAsync(HttpMethod.Post, path, new { version = await Version(api, s, m), fullName = "BO" }, s.Owner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, path, null, s.OtherAdmin, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Delete, path + "/" + second.MembershipContactId, new { version = await Version(api, s, m) }, s.Admin, HttpStatusCode.NoContent);
        await using var verify = db.OpenContext(); Assert.Single(await verify.MembershipContacts.ToArrayAsync()); Assert.Equal("global@example.test", (await verify.CompanyContacts.SingleAsync()).Value);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Tags_ConcurrencyStateTenantAssignmentIdempotencyAndMembershipFilter()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api); var path = s.Catalog + "/membership-tags";
        var tag = await api.PostAsync<MembershipTag>(path, new { name = "Strategic" }, s.Admin, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Post, path, new { name = "Strategic" }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path + "/" + tag.MembershipTagId, new { version = tag.Version + 1, name = "Stale" }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Put, path + "/" + tag.MembershipTagId, new { version = tag.Version, name = "Strategic partner" }, s.Admin, HttpStatusCode.OK);
        tag = await api.GetAsync<MembershipTag>(path + "/" + tag.MembershipTagId, s.Admin);
        Assert.Equal(1, (await api.GetAsync<MembershipPage<MembershipTag>>(path + "?search=partner&status=ACTIVE", s.Admin)).Total);
        var assign = Member(s, m) + "/tags/" + tag.MembershipTagId;
        await api.SendAsync(HttpMethod.Put, assign, new { version = await Version(api, s, m) }, s.Admin, HttpStatusCode.NoContent);
        var version = await Version(api, s, m); await api.SendAsync(HttpMethod.Put, assign, new { version }, s.Admin, HttpStatusCode.NoContent); Assert.Equal(version, await Version(api, s, m));
        Assert.Equal(1, (await api.GetAsync<MembershipPage<Membership>>(s.Catalog + "/memberships?tagId=" + tag.MembershipTagId, s.Admin)).Total);
        var foreign = await api.PostAsync<MembershipTag>(s.OtherCatalog + "/membership-tags", new { name = "Foreign" }, s.OtherAdmin, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Put, Member(s, m) + "/tags/" + foreign.MembershipTagId, new { version }, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Put, assign, new { version }, s.Owner, HttpStatusCode.Forbidden);
        await api.PostAsync<MembershipTag>(path + $"/{tag.MembershipTagId}/deactivate", new { version = tag.Version }, s.Admin);
        await api.SendAsync(HttpMethod.Put, assign, new { version }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Delete, assign, new { version }, s.Admin, HttpStatusCode.NoContent);
        Assert.Empty(await api.GetAsync<MembershipTag[]>(Member(s, m) + "/tags", s.Admin));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Units_FlexibleHierarchy_TenantIsolation_ActiveJoinLeaveRejoinHistoryAndStateGuards()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api);
        var types = s.Catalog + "/unit-types"; var units = s.Catalog + "/units";
        var type = await api.PostAsync<OrganizationUnitType>(types, new { code = "COMMITTEE", name = "Committee" }, s.Admin, HttpStatusCode.Created);
        var root = await api.PostAsync<OrganizationUnit>(units, new { unitTypeId = type.UnitTypeId, name = "Root" }, s.Admin, HttpStatusCode.Created);
        var child = await api.PostAsync<OrganizationUnit>(units, new { unitTypeId = type.UnitTypeId, parentUnitId = root.OrganizationUnitId, name = "Child" }, s.Admin, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Put, units + "/" + root.OrganizationUnitId, new { unitTypeId = type.UnitTypeId, parentUnitId = child.OrganizationUnitId, name = "Cycle" }, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, units, new { unitTypeId = type.UnitTypeId, parentUnitId = Guid.NewGuid(), name = "Foreign parent" }, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Post, types + $"/{type.UnitTypeId}/deactivate", null, s.Admin, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, units + $"/{root.OrganizationUnitId}/archive", null, s.Admin, HttpStatusCode.Conflict);
        var participation = units + $"/{child.OrganizationUnitId}/memberships/{m.MembershipId}";
        await api.PostAsync<OrganizationUnitMembership>(participation + "/join", new { version = await Version(api, s, m) }, s.Admin);
        var version = await Version(api, s, m); await api.PostAsync<OrganizationUnitMembership>(participation + "/join", new { version }, s.Admin); Assert.Equal(version, await Version(api, s, m));
        await api.SendAsync(HttpMethod.Post, units + $"/{child.OrganizationUnitId}/deactivate", null, s.Admin, HttpStatusCode.Conflict);
        await api.PostAsync<OrganizationUnitMembership>(participation + "/leave", new { version }, s.Admin);
        await api.PostAsync<OrganizationUnitMembership>(participation + "/join", new { version = await Version(api, s, m) }, s.Admin);
        await SetState(db, m.MembershipId, MembershipStatus.SUSPENDED);
        var view = await api.GetAsync<MembershipPage<UnitParticipation>>(units + $"/{child.OrganizationUnitId}/memberships", s.Admin); Assert.False(Assert.Single(view.Items).EffectivelyActive);
        await api.SendAsync(HttpMethod.Post, participation + "/join", new { version = await Version(api, s, m) }, s.Admin, HttpStatusCode.Conflict);
        await api.PostAsync<OrganizationUnitMembership>(participation + "/leave", new { version = await Version(api, s, m) }, s.Admin);
        await api.SendAsync(HttpMethod.Post, participation + "/join", new { version = await Version(api, s, m) }, s.OtherAdmin, HttpStatusCode.Forbidden);
        await api.PostAsync<OrganizationUnit>(units + $"/{child.OrganizationUnitId}/archive", new { }, s.Admin);
        await api.SendAsync(HttpMethod.Post, units + $"/{child.OrganizationUnitId}/activate", null, s.Admin, HttpStatusCode.Conflict);
        await using var verify = db.OpenContext(); Assert.Single(await verify.OrganizationUnitMemberships.ToArrayAsync());
        Assert.Equal(new[] { "UNIT_JOINED", "UNIT_LEFT", "UNIT_JOINED", "UNIT_LEFT" }, (await verify.MembershipHistories.OrderBy(x => x.OccurredAt).ToArrayAsync()).Select(x => x.EventType));
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Offers_OnlyOwnActiveMember_PublishingPeriodAndEffectiveVisibility_NoHistoricalDelete()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api); var path = Owner(s, m) + "/offers";
        var offer = await api.PostAsync<MemberOffer>(path, new { version = await Version(api, s, m), title = "Benefit", description = "Informational", validFrom = DateTimeOffset.UtcNow.AddHours(-1), validTo = DateTimeOffset.UtcNow.AddHours(1) }, s.Owner, HttpStatusCode.Created);
        await api.PostAsync<MemberOffer>(path + $"/{offer.MemberOfferId}/activate", new { version = await Version(api, s, m) }, s.Owner);
        Assert.True((await api.GetAsync<MemberOfferView>(path + "/" + offer.MemberOfferId, s.Owner)).EffectivelyVisible);
        await api.SendAsync(HttpMethod.Put, path + "/" + offer.MemberOfferId, new { version = 0, title = "Stale", description = "No" }, s.Owner, HttpStatusCode.Conflict);
        await api.SendAsync(HttpMethod.Post, path + $"/{offer.MemberOfferId}/expire", new { version = await Version(api, s, m) }, s.Owner, HttpStatusCode.Conflict);
        foreach (var state in new[] { MembershipStatus.PENDING_FEE, MembershipStatus.SUSPENDED, MembershipStatus.EXPIRED, MembershipStatus.CANCELLED })
        {
            await SetState(db, m.MembershipId, state);
            Assert.False((await api.GetAsync<MemberOfferView>(path + "/" + offer.MemberOfferId, s.Owner)).EffectivelyVisible);
            await api.SendAsync(HttpMethod.Post, path, new { version = await Version(api, s, m), title = "Blocked", description = "No" }, s.Owner, HttpStatusCode.Conflict);
            await api.SendAsync(HttpMethod.Post, path + $"/{offer.MemberOfferId}/activate", new { version = await Version(api, s, m) }, s.Owner, HttpStatusCode.Conflict);
        }
        await api.SendAsync(HttpMethod.Post, path, new { version = await Version(api, s, m), title = "Denied", description = "No" }, s.OtherOwner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, path, new { version = await Version(api, s, m), title = "Denied", description = "No" }, s.Admin, HttpStatusCode.Forbidden);
        await api.PostAsync<MemberOffer>(path + $"/{offer.MemberOfferId}/deactivate", new { version = await Version(api, s, m) }, s.Owner);
        await using var verify = db.OpenContext(); Assert.Equal(MemberOfferStatus.ARCHIVED, (await verify.MemberOffers.SingleAsync()).Status);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task NewAdminResources_ConsistentRoleIsolationAndForeignTenantRows()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api);
        var resources = new[] { s.Catalog + "/membership-tags", s.Catalog + "/unit-types", s.Catalog + "/units", Member(s, m) + "/contacts", Member(s, m) + "/tags", Member(s, m) + "/change-requests", Member(s, m) + "/offers", Member(s, m) + "/history" };
        foreach (var resource in resources)
        {
            foreach (var role in new[] { s.Owner, s.OtherAdmin, s.SuperAdmin, s.Custom, s.UnitStaff })
                await api.SendAsync(HttpMethod.Get, resource, null, role, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Get, resource, null, null, HttpStatusCode.Unauthorized);
        }
        var foreignType = await api.PostAsync<OrganizationUnitType>(s.OtherCatalog + "/unit-types", new { code = "FOREIGN", name = "Foreign" }, s.OtherAdmin, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Post, s.Catalog + "/units", new { unitTypeId = foreignType.UnitTypeId, name = "Forbidden reference" }, s.Admin, HttpStatusCode.NotFound);
        await api.SendAsync(HttpMethod.Get, s.Catalog + "/unit-types/" + foreignType.UnitTypeId, null, s.Admin, HttpStatusCode.NotFound);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task UnitAndOfferRemainingLifecycle_UpdatesSchedulingExpiryAndReadPagination()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api);
        var types = s.Catalog + "/unit-types"; var units = s.Catalog + "/units"; var offers = Owner(s, m) + "/offers";
        var type = await api.PostAsync<OrganizationUnitType>(types, new { code = "NETWORK", name = "Network" }, s.Admin, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Put, types + "/" + type.UnitTypeId, new { code = "NETWORK", name = "Updated Network" }, s.Admin, HttpStatusCode.OK);
        await api.PostAsync<OrganizationUnitType>(types + $"/{type.UnitTypeId}/deactivate", new { }, s.Admin);
        await api.SendAsync(HttpMethod.Post, units, new { unitTypeId = type.UnitTypeId, name = "Inactive type" }, s.Admin, HttpStatusCode.Conflict);
        await api.PostAsync<OrganizationUnitType>(types + $"/{type.UnitTypeId}/activate", new { }, s.Admin);
        var unit = await api.PostAsync<OrganizationUnit>(units, new { unitTypeId = type.UnitTypeId, name = "Network" }, s.Admin, HttpStatusCode.Created);
        await api.SendAsync(HttpMethod.Put, units + "/" + unit.OrganizationUnitId, new { unitTypeId = type.UnitTypeId, name = "Updated unit" }, s.Admin, HttpStatusCode.OK);
        await api.PostAsync<OrganizationUnit>(units + $"/{unit.OrganizationUnitId}/deactivate", new { }, s.Admin);
        await api.PostAsync<OrganizationUnit>(units + $"/{unit.OrganizationUnitId}/activate", new { }, s.Admin);
        Assert.Equal(1, (await api.GetAsync<MembershipPage<OrganizationUnit>>(units, s.Admin)).Total);
        Assert.Equal("Updated Network", (await api.GetAsync<OrganizationUnitType>(types + "/" + type.UnitTypeId, s.Admin)).Name);
        await api.SendAsync(HttpMethod.Get, units + "?page=0", null, s.Admin, HttpStatusCode.BadRequest);
        var offer = await api.PostAsync<MemberOffer>(offers, new { version = await Version(api, s, m), title = "Scheduled", description = "Info", validFrom = DateTimeOffset.UtcNow.AddDays(1), validTo = DateTimeOffset.UtcNow.AddDays(2) }, s.Owner, HttpStatusCode.Created);
        await api.PostAsync<MemberOffer>(offers + $"/{offer.MemberOfferId}/activate", new { version = await Version(api, s, m) }, s.Owner);
        Assert.False((await api.GetAsync<MemberOfferView>(offers + "/" + offer.MemberOfferId, s.Owner)).EffectivelyVisible);
        await api.SendAsync(HttpMethod.Put, offers + "/" + offer.MemberOfferId, new { version = await Version(api, s, m), title = "Updated", description = "Info", validFrom = DateTimeOffset.UtcNow.AddDays(-2), validTo = DateTimeOffset.UtcNow.AddDays(-1) }, s.Owner, HttpStatusCode.OK);
        Assert.Equal(MemberOfferStatus.EXPIRED, (await api.PostAsync<MemberOffer>(offers + $"/{offer.MemberOfferId}/expire", new { version = await Version(api, s, m) }, s.Owner)).Status);
        Assert.Equal(1, (await api.GetAsync<MembershipPage<MemberOfferView>>(Member(s, m) + "/offers", s.Admin)).Total);
        await api.SendAsync(HttpMethod.Post, offers, new { version = await Version(api, s, m), title = "Mass assignment", description = "Info", status = "ACTIVE" }, s.Owner, HttpStatusCode.BadRequest);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task ConcurrentInstances_OneLifecycleWinner_OnePrimaryWinner_AndOnePendingRequest()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var first = new BusinessApi(db); await using var second = new BusinessApi(db); var (s, m) = await Seed(db, first);
        second.Iam.Identities[s.Admin] = first.Iam.Identities[s.Admin]; second.Iam.Identities[s.Owner] = first.Iam.Identities[s.Owner];
        static async Task<HttpStatusCode> Send(BusinessApi api, string token, string path, object body)
        { using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body, options: BusinessApi.Json) }; request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); using var response = await api.Client.SendAsync(request); return response.StatusCode; }
        var version = await Version(first, s, m);
        var statuses = await Task.WhenAll(Send(first, s.Admin, Member(s, m) + "/suspend", new { version, reason = "Race" }), Send(second, s.Admin, Member(s, m) + "/cancel", new { version, reason = "Race" }));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, statuses.OrderBy(x => x));
        await SetState(db, m.MembershipId, MembershipStatus.ACTIVE); version = await Version(first, s, m);
        statuses = await Task.WhenAll(Send(first, s.Admin, Member(s, m) + "/contacts", new { version, fullName = "First", isPrimary = true }), Send(second, s.Admin, Member(s, m) + "/contacts", new { version, fullName = "Second", isPrimary = true }));
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, statuses.OrderBy(x => x));
        version = await Version(first, s, m);
        statuses = await Task.WhenAll(Send(first, s.Owner, Owner(s, m) + "/change-requests", new { version, requestType = "LEAVE_ASSOCIATION", reason = "Race" }), Send(second, s.Owner, Owner(s, m) + "/change-requests", new { version, requestType = "LEAVE_ASSOCIATION", reason = "Race" }));
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }, statuses.OrderBy(x => x));
        await using var verify = db.OpenContext(); Assert.Single(await verify.MembershipContacts.Where(x => x.IsPrimary).ToArrayAsync()); Assert.Single(await verify.MembershipChangeRequests.ToArrayAsync()); Assert.Single(await verify.MembershipHistories.ToArrayAsync());
    }
}
