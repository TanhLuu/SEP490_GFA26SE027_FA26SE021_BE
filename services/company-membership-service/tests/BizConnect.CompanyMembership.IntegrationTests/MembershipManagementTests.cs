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
        var s = new MembershipScenario(); await s.SeedAsync(db, api); var package = await s.PackageAsync(api);
        var now = DateTimeOffset.UtcNow;
        var member = new Membership { MembershipId = Guid.NewGuid(), CompanyId = s.Company.CompanyId, TenantId = s.Tenant, PackageId = package.PackageId,
            SourceType = MembershipSourceType.APPLICATION, Status = status, CreatedAt = now, UpdatedAt = now,
            EndsAt = status == MembershipStatus.PENDING_FEE ? null : now.AddDays(30), BillingInvoiceId = status == MembershipStatus.PENDING_FEE ? null : Guid.NewGuid(),
            StartsAt = status == MembershipStatus.PENDING_FEE ? null : now.AddDays(-3), ActivatedAt = status == MembershipStatus.PENDING_FEE ? null : now.AddDays(-3) };
        await using var context = db.OpenContext(); context.Add(member); await context.SaveChangesAsync(); return (s, member);
    }
    private static string Member(MembershipScenario s, Membership m) => s.Catalog + "/memberships/" + m.MembershipId;
    private static string Owner(MembershipScenario s, Membership m) => $"/api/companies/{s.Company.CompanyId}/memberships/{m.MembershipId}";
    private static async Task<long> Version(BusinessApi api, MembershipScenario s, Membership m) => (await api.GetAsync<Membership>(Member(s, m), s.Admin)).Version;
    // Assertion steps composed by named risk workflows; these require an isolated PostgreSQL database.
    public async Task DirectLifecycle_ReasonVersionHistoryAndExpiredRestore()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api);
        var path = Member(s, m);
        await api.SendAsync(HttpMethod.Post, path + "/suspend", new { version = await Version(api, s, m), reason = " " }, s.Admin, HttpStatusCode.BadRequest);
        var suspended = await api.PostAsync<Membership>(path + "/suspend", new { version = await Version(api, s, m), reason = "Eligibility" }, s.Admin);
        Assert.Equal(MembershipStatus.SUSPENDED, suspended.Status);
        await api.SendAsync(HttpMethod.Post, path + "/cancel", new { version = suspended.Version - 1, reason = "Stale" }, s.Admin, HttpStatusCode.Conflict);
        await using (var context = db.OpenContext())
        {
            var row = await context.Memberships.SingleAsync(x => x.MembershipId == m.MembershipId);
            row.EndsAt = DateTimeOffset.UtcNow.AddSeconds(-1); await context.SaveChangesAsync();
        }
        // Unfreezing an elapsed term permits repurchasing, not free active access.
        var restored = await api.PostAsync<Membership>(path + "/restore", new { version = await Version(api, s, m) }, s.Admin);
        Assert.Equal(MembershipStatus.EXPIRED, restored.Status);
        var left = await api.PostAsync<Membership>(Owner(s, m) + "/leave", new { version = restored.Version }, s.Owner);
        Assert.Equal(MembershipStatus.CANCELLED, left.Status);
        var history = await api.GetAsync<MembershipHistory[]>(path + "/history", s.Admin);
        Assert.Equal(new[] { "SUSPENDED", "RESTORED", "LEFT" }, history.Select(x => x.EventType));
        Assert.Equal(3, (await api.GetAsync<MembershipHistory[]>(Owner(s, m) + "/history", s.Owner)).Length);
    }
    public async Task DirectActions_EnforceTenantOwnerAndRoleIsolation()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api);
        foreach (var identity in new[] { s.Owner, s.OtherAdmin, s.SuperAdmin, s.Custom })
            await api.SendAsync(HttpMethod.Post, Member(s, m) + "/suspend", new { version = 0, reason = "Denied" }, identity, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, Owner(s, m) + "/leave", new { version = 0 }, s.OtherOwner, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Post, Owner(s, m) + "/leave", new { version = 0 }, null, HttpStatusCode.Unauthorized);
        await using var verify = db.OpenContext(); Assert.Empty(await verify.MembershipHistories.ToArrayAsync());
    }
    public async Task ConcurrentInstances_OneDirectLifecycleWinner()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var first = new BusinessApi(db); await using var second = new BusinessApi(db); var (s, m) = await Seed(db, first);
        second.Iam.Identities[s.Owner] = first.Iam.Identities[s.Owner];
        static async Task<HttpStatusCode> Send(BusinessApi api, string token, string path, object body)
        { using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body, options: BusinessApi.Json) }; request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); using var response = await api.Client.SendAsync(request); return response.StatusCode; }
        var version = await Version(first, s, m);
        var statuses = await Task.WhenAll(Send(first, s.Owner, Owner(s, m) + "/leave", new { version }), Send(second, s.Owner, Owner(s, m) + "/leave", new { version }));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, statuses.OrderBy(x => x));
        await using var verify = db.OpenContext(); Assert.Single(await verify.MembershipHistories.ToArrayAsync());
    }
    public async Task History_ConsistentRoleIsolation()
    {
        await using var db = await fixture.CreateDatabaseAsync(); await using var api = new BusinessApi(db); var (s, m) = await Seed(db, api);
        foreach (var role in new[] { s.Owner, s.OtherAdmin, s.SuperAdmin, s.Custom })
            await api.SendAsync(HttpMethod.Get, Member(s, m) + "/history", null, role, HttpStatusCode.Forbidden);
        await api.SendAsync(HttpMethod.Get, Member(s, m) + "/history", null, null, HttpStatusCode.Unauthorized);
    }
}
