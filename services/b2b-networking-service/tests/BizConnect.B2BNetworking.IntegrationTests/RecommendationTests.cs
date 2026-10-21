using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Recommendations;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class RecommendationTests
{
    private sealed class Clock : IClock { public DateTimeOffset UtcNow { get; set; } = new(2026, 10, 12, 12, 0, 0, TimeSpan.Zero); }
    private sealed record Setup(Guid Owner, Guid Tenant, Guid Alpha, Guid Beta, Guid BetaMembership, BusinessNeed Need);

    [Fact]
    public async Task BackgroundLists_FollowSubjectMemberAndExclusionChanges_AndSurviveFailures()
    {
        var clock = new Clock();
        await using var f = new FoundationFactory(clock, verifiedMatching: true); await f.InitializeAsync();
        var s = await Seed(f, clock);
        using var owner = Client(f, s.Owner);

        // 1. A newly eligible need/opportunity gets a pending list; reads never call AI.
        var sweep = await Sweep(f);
        Assert.Equal(3, sweep.Created); // the buyer and two opposing seller posts each have their own list
        var pending = await NeedView(owner, s);
        Assert.Equal("PENDING", pending.Status); Assert.True(pending.Refreshing); Assert.Empty(pending.Items);
        Assert.Empty(f.Matching.Captured);

        // 2. Background refresh ranks association members; the owner is projected but excluded.
        Assert.Equal(1, await RefreshDue(f, clock, s.Need.BusinessNeedId));
        var needContext = Assert.Single(f.Matching.Captured, x => x.Subject.SubjectType == "NEED");
        Assert.Equal(new[] { s.Alpha, s.Beta }.Order(), needContext.Candidates.Select(x => x.CompanyId).Order());
        Assert.Equal([s.Owner], needContext.ExcludedCompanies.Select(x => x.CompanyId));
        var ready = await NeedView(owner, s);
        Assert.Equal("READY", ready.Status); Assert.False(ready.Refreshing); Assert.Null(ready.LastErrorCode);
        Assert.Equal([1, 2], ready.Items.Select(x => x.Rank));
        Assert.All(ready.Items, x => { Assert.Equal(clock.UtcNow, x.FirstRecommendedAt); Assert.True(x.IsNew); });
        // In-app notification: one push per need with the number of first-time partners, then a badge until seen.
        Assert.Equal([(s.Owner, s.Need.BusinessNeedId, s.Tenant, 2)], f.RecommendationPushes.Pushes);
        Assert.Equal(2, (await NewCount(owner, s)).NewCount);
        using (var seen = await owner.PostAsJsonAsync($"{NeedPath(s)}/seen", new { tenantId = s.Tenant, companyIds = ready.Items.Select(x => x.CompanyId) }))
            Assert.Equal(HttpStatusCode.NoContent, seen.StatusCode);
        Assert.Equal(0, (await NewCount(owner, s)).NewCount);
        Assert.All((await NeedView(owner, s)).Items, x => Assert.False(x.IsNew));
        Assert.Equal(0, (await Sweep(f)).MarkedDirty);                                          // nothing changed

        // 3. A member's profile change refreshes every list of that association; the old list stays visible meanwhile.
        await f.SendAsync(FoundationFactory.Company(s.Alpha, "Alpha renamed", version: 2));
        Assert.Equal(1, (await Sweep(f)).MarkedDirty);
        var refreshing = await NeedView(owner, s);
        Assert.True(refreshing.Refreshing); Assert.Equal(2, refreshing.Items.Count);
        f.Matching.Captured.Clear(); Assert.Equal(1, await RefreshDue(f, clock, s.Need.BusinessNeedId));
        Assert.Contains("Alpha renamed", (await NeedView(owner, s)).Items.Select(x => x.DisplayName));
        Assert.Single(f.RecommendationPushes.Pushes);                                           // known partners are not re-announced
        Assert.Equal(0, (await NewCount(owner, s)).NewCount);

        // A new member that matches is announced once and counted as new.
        var gamma = Guid.NewGuid(); var gammaMembership = Guid.NewGuid();
        await f.SendAsync(FoundationFactory.Company(gamma, "Gamma")); await f.SendAsync(FoundationFactory.Membership(s.Tenant, gamma, gammaMembership));
        await Offer(f, s.Tenant, gamma, clock);
        await Sweep(f); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        Assert.Equal((s.Owner, s.Need.BusinessNeedId, s.Tenant, 1), f.RecommendationPushes.Pushes[^1]);
        Assert.Equal(1, (await NewCount(owner, s)).NewCount);
        Assert.True(Assert.Single((await NeedView(owner, s)).Items, x => x.CompanyId == gamma).IsNew);
        await f.SendAsync(FoundationFactory.Membership(s.Tenant, gamma, gammaMembership, version: 2, status: "SUSPENDED"));
        Assert.Equal(0, (await NewCount(owner, s)).NewCount);                                   // only visible partners count

        // 4. Current eligibility wins immediately at read time: suspended member, blocked partner.
        await f.SendAsync(FoundationFactory.Membership(s.Tenant, s.Beta, s.BetaMembership, version: 2, status: "SUSPENDED"));
        Assert.Equal([s.Alpha], (await NeedView(owner, s)).Items.Where(x => x.CompanyId != gamma).Select(x => x.CompanyId));
        await f.InspectAsync(async db =>
        {
            var blocked = Connection.Request(s.Owner, s.Alpha, clock.UtcNow); blocked.Transition(s.Owner, "BLOCKED", 0, clock.UtcNow);
            db.Connections.Add(blocked); await db.SaveChangesAsync();
        });
        Assert.DoesNotContain(s.Alpha, (await NeedView(owner, s)).Items.Select(x => x.CompanyId));
        Assert.True((await Sweep(f)).MarkedDirty >= 1);
        f.Matching.Captured.Clear(); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        var afterBlock = Assert.Single(f.Matching.Captured, x => x.Subject.SubjectType == "NEED");
        Assert.Contains(s.Alpha, afterBlock.ExcludedCompanies.Select(x => x.CompanyId));
        Assert.DoesNotContain(s.Beta, afterBlock.Candidates.Concat(afterBlock.ExcludedCompanies).Select(x => x.CompanyId));
        await f.InspectAsync(async db => { await db.Connections.ExecuteDeleteAsync(); });
        await f.SendAsync(FoundationFactory.Membership(s.Tenant, s.Beta, s.BetaMembership, version: 3, status: "ACTIVE"));
        await Sweep(f); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        Assert.Equal(2, (await NeedView(owner, s)).Items.Count(x => x.CompanyId != gamma));

        // 5. Dismissing a partner hides it and refills the list without it; restoring brings it back.
        using (var dismissed = await owner.PutAsync($"{NeedPath(s)}/{s.Alpha}/dismissal", null)) Assert.Equal(HttpStatusCode.NoContent, dismissed.StatusCode);
        var withoutAlpha = await NeedView(owner, s);
        Assert.True(withoutAlpha.Refreshing); Assert.DoesNotContain(s.Alpha, withoutAlpha.Items.Select(x => x.CompanyId));
        f.Matching.Captured.Clear(); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        Assert.Contains(s.Alpha, Assert.Single(f.Matching.Captured).ExcludedCompanies.Select(x => x.CompanyId));
        using (var restored = await owner.DeleteAsync($"{NeedPath(s)}/{s.Alpha}/dismissal")) Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);
        await RefreshDue(f, clock, s.Need.BusinessNeedId);
        Assert.Contains(s.Alpha, (await NeedView(owner, s)).Items.Select(x => x.CompanyId));
        using (var foreign = await owner.PutAsync($"{NeedPath(s)}/{Guid.NewGuid()}/dismissal", null)) Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        // 6. AI failure keeps the previous list, reports the error and backs off.
        f.Matching.Fail = true;
        await f.SendAsync(FoundationFactory.Company(s.Beta, "Beta renamed", version: 2)); await Sweep(f);
        await RefreshDue(f, clock, s.Need.BusinessNeedId);
        var failed = await NeedView(owner, s);
        Assert.Equal("AI_MATCHING_UNAVAILABLE", failed.LastErrorCode); Assert.True(failed.Refreshing); Assert.Equal(2, failed.Items.Count(x => x.CompanyId != gamma));
        f.Matching.Captured.Clear(); Assert.Equal(0, await RefreshDue(f, clock, s.Need.BusinessNeedId));                // still backing off
        f.Matching.Fail = false; clock.UtcNow = clock.UtcNow.AddMinutes(3);
        Assert.Equal(1, await RefreshDue(f, clock, s.Need.BusinessNeedId));
        Assert.Null((await NeedView(owner, s)).LastErrorCode);

        // 7. Package disabled: no AI call, previous list kept; enabled again: refreshed.
        f.Packages.Enabled = false; await f.SendAsync(FoundationFactory.Company(s.Beta, "Beta again", version: 3)); await Sweep(f);
        f.Matching.Captured.Clear(); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        Assert.Empty(f.Matching.Captured);
        f.Packages.Enabled = true; clock.UtcNow = clock.UtcNow.AddMinutes(3); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        Assert.Equal("READY", (await NeedView(owner, s)).Status); Assert.Null((await NeedView(owner, s)).LastErrorCode);

        // 8. A closed need is no longer recommendable: its list is removed and reads say why.
        await f.InspectAsync(async db =>
        {
            var need = await db.BusinessNeeds.SingleAsync(x => x.BusinessNeedId == s.Need.BusinessNeedId);
            need.Close(need.Version, clock.UtcNow); await db.SaveChangesAsync();
        });
        await Sweep(f); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        await f.InspectAsync(async db => Assert.False(await db.NeedRecommendationSets.AnyAsync(x => x.BusinessNeedId == s.Need.BusinessNeedId)));
        using var closed = await owner.GetAsync(NeedPath(s) + $"?tenantId={s.Tenant}");
        Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode); Assert.Contains("MATCHING_NEED_NOT_EFFECTIVE", await closed.Content.ReadAsStringAsync());
        Assert.Equal(0, (await Sweep(f)).Created);                                                // not recreated
    }

    [Fact]
    public async Task ManualRefreshStoresTheList_OverviewAndAuthorization()
    {
        var clock = new Clock();
        await using var f = new FoundationFactory(clock, verifiedMatching: true); await f.InitializeAsync();
        var s = await Seed(f, clock);
        using var owner = Client(f, s.Owner); using var other = Client(f, s.Alpha);
        using var manager = Client(f, s.Owner, s.Tenant, "ASSOCIATION_ADMIN");

        using (var post = await owner.PostAsJsonAsync(NeedPath(s), new { tenantId = s.Tenant, topK = 1 }))
        {
            Assert.Equal(HttpStatusCode.OK, post.StatusCode);
            Assert.Single((await post.Content.ReadFromJsonAsync<Application.Matching.RecommendationsView>())!.Items);  // topK honoured
        }
        var stored = await NeedView(owner, s);
        Assert.Equal("READY", stored.Status); Assert.Equal(2, stored.Items.Count);                      // the stored list keeps more
        Assert.Equal(0, (await Sweep(f)).MarkedDirty);                                                // computed versions match

        var overview = await Get<PagedResult<NeedRecommendationsSummary>>(owner, $"/api/companies/{s.Owner}/b2b/recommendations?tenantId={s.Tenant}&perNeed=1");
        var summary = Assert.Single(overview.Items);
        Assert.Equal(s.Need.BusinessNeedId, summary.BusinessNeedId); Assert.Single(summary.Recommendations.Items);
        Assert.Equal(2, summary.NewCount);                                                              // counts the whole list
        Assert.Empty(f.RecommendationPushes.Pushes);                                                   // interactive run: no push

        using (var foreign = await other.GetAsync($"/api/companies/{s.Owner}/b2b/needs/{s.Need.BusinessNeedId}/recommendations?tenantId={s.Tenant}"))
            Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        using (var wrongTenant = await owner.GetAsync(NeedPath(s) + $"?tenantId={Guid.NewGuid()}"))
            Assert.Equal(HttpStatusCode.Forbidden, wrongTenant.StatusCode);
        using (var badTopK = await owner.GetAsync(NeedPath(s) + $"?tenantId={s.Tenant}&topK=500")) Assert.Equal(HttpStatusCode.BadRequest, badTopK.StatusCode);
    }

    [Fact]
    public async Task SeenOnlyClearsDisplayedPartnersInAnAuthorizedTenant()
    {
        var clock = new Clock();
        await using var f = new FoundationFactory(clock, verifiedMatching: true);
        await f.InitializeAsync(); var s = await Seed(f, clock);
        using var owner = Client(f, s.Owner); using var other = Client(f, s.Alpha);
        await Sweep(f); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        var ready = await NeedView(owner, s);
        var first = ready.Items[0].CompanyId; var unseen = ready.Items[1].CompanyId;
        using (var seen = await owner.PostAsJsonAsync($"{NeedPath(s)}/seen", new { tenantId = s.Tenant, companyIds = new[] { first } }))
            Assert.Equal(HttpStatusCode.NoContent, seen.StatusCode);
        var after = await NeedView(owner, s);
        Assert.False(Assert.Single(after.Items, x => x.CompanyId == first).IsNew);
        Assert.True(Assert.Single(after.Items, x => x.CompanyId == unseen).IsNew);
        using (var wrongTenant = await owner.PostAsJsonAsync($"{NeedPath(s)}/seen", new { tenantId = Guid.NewGuid(), companyIds = new[] { unseen } }))
            Assert.Equal(HttpStatusCode.Forbidden, wrongTenant.StatusCode);
        using (var foreign = await other.PostAsJsonAsync($"{NeedPath(s)}/seen", new { tenantId = s.Tenant, companyIds = new[] { unseen } }))
            Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        using (var missingIds = await owner.PostAsJsonAsync($"{NeedPath(s)}/seen", new { tenantId = s.Tenant, companyIds = Array.Empty<Guid>() }))
            Assert.Equal(HttpStatusCode.BadRequest, missingIds.StatusCode);
        using (var unknown = await owner.PostAsJsonAsync($"{NeedPath(s)}/seen", new { tenantId = s.Tenant, companyIds = new[] { Guid.NewGuid() } }))
            Assert.Equal(HttpStatusCode.NoContent, unknown.StatusCode);
        Assert.Equal(1, (await NewCount(owner, s)).NewCount);
    }

    private static async Task<Setup> Seed(FoundationFactory f, Clock clock)
    {
        var owner = Guid.NewGuid(); var tenant = Guid.NewGuid(); var alpha = Guid.NewGuid(); var beta = Guid.NewGuid(); var betaMembership = Guid.NewGuid();
        foreach (var id in new[] { owner, alpha })
        {
            await f.SendAsync(FoundationFactory.Company(id, "Company " + id));
            await f.SendAsync(FoundationFactory.Membership(tenant, id));
        }
        await f.SendAsync(FoundationFactory.Company(beta, "Company " + beta));
        await f.SendAsync(FoundationFactory.Membership(tenant, beta, betaMembership));
        var need = BusinessNeed.Create(owner, Guid.NewGuid(), new("Cần đối tác ERP", "Triển khai phần mềm kế toán", "BUY"),
            [tenant], clock.UtcNow);
        need.Activate(0, clock.UtcNow, 30);
        await f.InspectAsync(async db => { db.BusinessNeeds.Add(need); await db.SaveChangesAsync(); });
        await Offer(f, tenant, alpha, clock);
        await Offer(f, tenant, beta, clock);
        return new(owner, tenant, alpha, beta, betaMembership, need);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChangedOrClosedWinningPostIsHiddenImmediatelyAndQueuedForRefresh(bool close)
    {
        var clock = new Clock();
        await using var f = new FoundationFactory(clock, verifiedMatching: true);
        await f.InitializeAsync(); var s = await Seed(f, clock);
        using var owner = Client(f, s.Owner);
        await Sweep(f); await RefreshDue(f, clock, s.Need.BusinessNeedId);
        var old = Assert.Single((await NeedView(owner, s)).Items, x => x.CompanyId == s.Beta);
        var postId = old.RelatedPost!.BusinessNeedId;
        f.Matching.Captured.Clear();
        await f.InspectAsync(async db => {
            var post = await db.BusinessNeeds.Include(x => x.Scopes).SingleAsync(x => x.BusinessNeedId == postId);
            if (close) post.Close(post.Version, clock.UtcNow);
            else post.Update(new("Cung cấp ERP bản mới", "Điều kiện giao dịch mới", "SELL"), [s.Tenant], post.Version, clock.UtcNow);
            await db.SaveChangesAsync();
        });
        var pending = await NeedView(owner, s);
        Assert.DoesNotContain(pending.Items, x => x.CompanyId == s.Beta);
        Assert.True(pending.Refreshing);
        Assert.Empty(f.Matching.Captured); // reading only queues the durable worker
        await RefreshDue(f, clock, s.Need.BusinessNeedId);
        var refreshed = await NeedView(owner, s);
        Assert.False(refreshed.Refreshing);
        if (close) Assert.DoesNotContain(refreshed.Items, x => x.CompanyId == s.Beta);
        else Assert.Equal("Cung cấp ERP bản mới", Assert.Single(refreshed.Items, x => x.CompanyId == s.Beta).RelatedPost!.Title);
    }

    private static async Task Offer(FoundationFactory f, Guid tenant, Guid company, Clock clock)
    {
        var offer = BusinessNeed.Create(company, Guid.NewGuid(), new("Cung cấp ERP", "Phần mềm kế toán", "SELL"), [tenant], clock.UtcNow);
        offer.Activate(0, clock.UtcNow, 30);
        await f.InspectAsync(async db => { db.BusinessNeeds.Add(offer); await db.SaveChangesAsync(); });
    }

    private static async Task<RecommendationMaintenance.SweepResult> Sweep(FoundationFactory f)
    {
        using var scope = f.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RecommendationMaintenance>().SweepAsync(default);
    }

    private static async Task<int> RefreshDue(FoundationFactory f, Clock clock, Guid subject)
    {
        IReadOnlyList<RecommendationKey> due;
        using (var scope = f.Services.CreateScope())
            due = await scope.ServiceProvider.GetRequiredService<IRecommendationRepository>().DueAsync(clock.UtcNow, 50, default);
        due = due.Where(x => x.SubjectId == subject).ToArray(); // exercise the buyer's refresh; seller lists are independent
        foreach (var key in due)
        {
            using var scope = f.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<RecommendationRefresher>().ProcessAsync(key, default);
        }
        return due.Count;
    }

    private static Task<NewRecommendationsCountView> NewCount(HttpClient c, Setup s) =>
        Get<NewRecommendationsCountView>(c, $"/api/companies/{s.Owner}/b2b/recommendations/new-count?tenantId={s.Tenant}");

    private static HttpClient Client(FoundationFactory f, Guid company, Guid? tenant = null, string role = "BUSINESS_OWNER")
    {
        var c = f.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            FoundationFactory.Token(company, role: role, tenantId: tenant, staffPermission: true));
        return c;
    }
    private static string NeedPath(Setup s) => $"/api/companies/{s.Owner}/b2b/needs/{s.Need.BusinessNeedId}/recommendations";
    private static Task<StoredRecommendationsView> NeedView(HttpClient c, Setup s) => Get<StoredRecommendationsView>(c, NeedPath(s) + $"?tenantId={s.Tenant}");
    private static async Task<T> Get<T>(HttpClient c, string path)
    {
        using var r = await c.GetAsync(path);
        Assert.True(r.StatusCode == HttpStatusCode.OK, $"{path}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>())!;
    }
}
