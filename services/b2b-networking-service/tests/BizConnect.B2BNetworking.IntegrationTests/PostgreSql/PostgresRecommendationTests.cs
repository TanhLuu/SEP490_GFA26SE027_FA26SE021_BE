using BizConnect.B2BNetworking.Application.Recommendations;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

[Collection("PostgresVerification"), Trait("Category", "PostgresVerification")]
public sealed class PostgresRecommendationTests(PostgresFixture fixture)
{
    private static readonly DateTimeOffset Now = new(2026, 10, 12, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Postgres_RecommendationLists_CascadeWithScopeAndCompany_AndClaimIsExclusive()
    {
        await using var database = await fixture.DatabaseAsync();
        var owner = Guid.NewGuid(); var partner = Guid.NewGuid(); var other = Guid.NewGuid();
        var tenantA = Guid.NewGuid(); var tenantB = Guid.NewGuid();
        var need = BusinessNeed.Create(owner, Guid.NewGuid(), new("Cần đối tác ERP", "Triển khai phần mềm", "BUY"),
            [tenantA, tenantB], Now);
        need.Activate(0, Now, 30);
        await using (var db = database.Context())
        {
            foreach (var id in new[] { owner, partner, other })
                db.Companies.Add(new CompanySearchProjection { CompanyId = id, DisplayName = "Company",
                    Status = "ACTIVE", SourceVersion = 1, UpdatedAt = Now });
            db.BusinessNeeds.Add(need); await db.SaveChangesAsync();
        }
        var keyA = new RecommendationKey(RecommendationKey.Need, need.BusinessNeedId, tenantA);
        var keyB = keyA with { TenantId = tenantB };
        await using (var db = database.Context())
        {
            var store = new RecommendationRepository(db, new SystemClock());
            Assert.Equal(2, await store.CreateAsync([keyA, keyB], Now, default));
            Assert.Equal(0, await store.CreateAsync([keyA], Now, default));             // idempotent under the composite key
            Assert.True(await store.SaveAsync(keyA, need.Version, new string('a', 64), Guid.NewGuid(),
                [new(partner, 0.8, 1), new(other, 0.3, 1)], Now, default));
            Assert.True(await store.SaveAsync(keyB, need.Version, new string('b', 64), null, [new(partner, 0.5, 1)], Now, default));
            await store.RecordRecommendedAsync(need.BusinessNeedId, [partner, other], Now, default);
            await store.SetDismissedAsync(need.BusinessNeedId, other, true, Now, default);
        }

        // Exactly one of two concurrent workers claims a due list (optimistic Version token).
        await using (var db = database.Context()) Assert.Equal(1, await new RecommendationRepository(db, new SystemClock()).MarkDirtyAsync([keyA], Now, default));
        bool first, second;
        await using (var a = database.Context())
        await using (var b = database.Context())
        {
            var results = await Task.WhenAll(new RecommendationRepository(a, new SystemClock()).ClaimAsync(keyA, Now, TimeSpan.FromMinutes(5), default),
                new RecommendationRepository(b, new SystemClock()).ClaimAsync(keyA, Now, TimeSpan.FromMinutes(5), default));
            (first, second) = (results[0], results[1]);
        }
        Assert.True(first ^ second);

        // Removing an association from the need's scope removes that association's list (and items) only.
        await using (var db = database.Context())
        {
            var tracked = await db.BusinessNeeds.Include(x => x.Scopes).SingleAsync(x => x.BusinessNeedId == need.BusinessNeedId);
            tracked.Update(tracked.Details, [tenantA], tracked.Version, Now.AddMinutes(1));
            await db.SaveChangesAsync();
        }
        await using (var db = database.Context())
        {
            Assert.Equal([tenantA], await db.NeedRecommendationSets.Select(x => x.TenantId).ToListAsync());
            Assert.Equal(2, await db.NeedRecommendationItems.CountAsync());
            Assert.Equal(2, await db.NeedRecommendationFeedback.CountAsync());
            // A company leaving the directory projection removes its recommendations and feedback.
            await db.Companies.Where(x => x.CompanyId == other).ExecuteDeleteAsync();
            Assert.Equal([partner], await db.NeedRecommendationItems.Select(x => x.CompanyId).ToListAsync());
            Assert.Equal([partner], await db.NeedRecommendationFeedback.Select(x => x.RecommendedCompanyId).ToListAsync());
        }
    }
}
