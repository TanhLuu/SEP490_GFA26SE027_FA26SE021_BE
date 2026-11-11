using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.ProductCategories;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using BizConnect.Report5;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class ProductCategoryDbFixture : Report5Postgres<B2BNetworkingDbContext>
{
    public override B2BNetworkingDbContext Open() => new(new DbContextOptionsBuilder<B2BNetworkingDbContext>().UseNpgsql(ConnectionString).Options);
}

public sealed class ProductCategoryPersistenceTests(ProductCategoryDbFixture fixture) : IClassFixture<ProductCategoryDbFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 0, 0, 0, TimeSpan.Zero);
    private static string Code() => "TEST_" + Guid.NewGuid().ToString("N").ToUpperInvariant();
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => Now; }

    [Fact]
    public async Task Database_rejects_third_level_self_reference_duplicate_code_and_sibling_name()
    {
        await using var read = fixture.Open();
        var leaf = await read.ProductCategories.AsNoTracking().FirstAsync(x => x.ParentId != null);
        var root = await read.ProductCategories.AsNoTracking().FirstAsync(x => x.ParentId == null);
        async Task Reject(ProductCategory row, string error)
        { await using var db = fixture.Open(); db.ProductCategories.Add(row); await ProductCategoryDbFixture.Reject(() => db.SaveChangesAsync(), error); }
        await Reject(ProductCategoryRules.Create(Code(), "Third level", leaf.ProductCategoryId, null, true, Now), PostgresErrorCodes.CheckViolation);
        var self = ProductCategoryRules.Create(Code(), "Self", null, 0, true, Now); self.ParentId = self.ProductCategoryId;
        await Reject(self, PostgresErrorCodes.CheckViolation);
        await Reject(ProductCategoryRules.Create(root.Code, "Different name", null, 0, true, Now), PostgresErrorCodes.UniqueViolation);
        await Reject(ProductCategoryRules.Create(Code(), leaf.Name, leaf.ParentId, null, true, Now), PostgresErrorCodes.UniqueViolation);
        await Reject(ProductCategoryRules.Create(Code(), root.Name, null, 0, true, Now), PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Store_blocks_case_insensitive_duplicates_in_use_deletes_and_disabled_parent_selection()
    {
        await using var db = fixture.Open(); var store = new ProductCategoryStore(db);
        var root = await store.SaveAsync(null, new(Code(), Code(), SortOrder: 0), Now, default);
        var leaf = await store.SaveAsync(null, new(Code(), "Coffee", root.ProductCategoryId), Now, default);
        var duplicate = await Assert.ThrowsAsync<RequestFailure>(() => store.SaveAsync(null, new(Code(), "coffee", root.ProductCategoryId), Now, default));
        Assert.Equal("PRODUCT_CATEGORY_SAVE_CONFLICT", duplicate.Code);
        Assert.Equal("PRODUCT_CATEGORY_IN_USE", (await Assert.ThrowsAsync<RequestFailure>(() => store.DeleteAsync(root.ProductCategoryId, root.Version, default))).Code);
        var post = BusinessNeedRules.Create(Guid.NewGuid(), Guid.NewGuid(), new("Coffee", "Coffee supply", "SELL", ProductCategoryId: leaf.ProductCategoryId), [Guid.NewGuid()], Now);
        db.BusinessNeeds.Add(post); await db.SaveChangesAsync();
        Assert.Equal("PRODUCT_CATEGORY_IN_USE", (await Assert.ThrowsAsync<RequestFailure>(() => store.DeleteAsync(leaf.ProductCategoryId, leaf.Version, default))).Code);
        Assert.Equal("PRODUCT_CATEGORY_IN_USE", (await Assert.ThrowsAsync<RequestFailure>(() => store.SaveAsync(leaf.ProductCategoryId,
            new(leaf.Code, leaf.Name, ParentId: null, SortOrder: 0, ExpectedVersion: leaf.Version), Now, default))).Code);
        await store.SaveAsync(root.ProductCategoryId, new(root.Code, root.Name, SortOrder: root.SortOrder, IsActive: false, ExpectedVersion: root.Version), Now, default);
        Assert.Equal("PRODUCT_CATEGORY_INACTIVE", (await Assert.ThrowsAsync<BusinessNeedRuleViolation>(() => new BusinessNeedStore(db, new Clock()).SelectableCategoryAsync(leaf.ProductCategoryId, default))).Message);
        Assert.Equal(leaf.ProductCategoryId, (await db.BusinessNeeds.AsNoTracking().SingleAsync(x => x.BusinessNeedId == post.BusinessNeedId)).ProductCategoryId);
    }

    [Fact]
    public async Task Group_and_leaf_filters_preserve_membership_scope_and_uncategorized_catalog_posts()
    {
        await using var db = fixture.Open(); var catalog = new ProductCategoryStore(db);
        var root = await catalog.SaveAsync(null, new(Code(), Code(), SortOrder: 0), Now, default);
        var first = await catalog.SaveAsync(null, new(Code(), "First", root.ProductCategoryId), Now, default);
        var second = await catalog.SaveAsync(null, new(Code(), "Second", root.ProductCategoryId), Now, default);
        var caller = Guid.NewGuid(); var owner = Guid.NewGuid(); var tenant = Guid.NewGuid();
        foreach (var company in new[] { caller, owner }) {
            db.Companies.Add(new() { CompanyId = company, DisplayName = "Member", Status = "ACTIVE", UpdatedAt = Now });
            db.Memberships.Add(new() { MembershipId = Guid.NewGuid(), CompanyId = company, TenantId = tenant, Status = "ACTIVE", UpdatedAt = Now });
        }
        BusinessNeed Post(Guid? category, string direction = "SELL", Guid? scope = null) {
            var item = BusinessNeedRules.Create(owner, Guid.NewGuid(), new("Product", "Product description", direction, ProductCategoryId: category ?? first.ProductCategoryId), [scope ?? tenant], Now);
            item.Activate(0, Now); if (category is null) item.ProductCategoryId = null;
            db.BusinessNeeds.Add(item); return item;
        }
        var a = Post(first.ProductCategoryId); var b = Post(second.ProductCategoryId); var legacy = Post(null);
        Post(first.ProductCategoryId, "BUY"); Post(first.ProductCategoryId, scope: Guid.NewGuid());
        await db.SaveChangesAsync();
        var store = new BusinessNeedStore(db, new Clock());
        var filter = new SearchBusinessNeedsQuery(tenant, NeedType: "SELL", CompanyId: owner, ProductCategoryId: root.ProductCategoryId);
        var group = await store.SearchAsync(filter, caller, default);
        Assert.Equal(new[] { a.BusinessNeedId, b.BusinessNeedId }.Order(), group.Items.Select(x => x.BusinessNeedId).Order());
        Assert.All(group.Items, x => Assert.Equal(root.Name, x.ProductCategory!.ParentName));
        Assert.Equal(a.BusinessNeedId, Assert.Single((await store.SearchAsync(filter with { ProductCategoryId = first.ProductCategoryId }, caller, default)).Items).BusinessNeedId);
        var all = await store.SearchAsync(filter with { ProductCategoryId = null }, caller, default);
        Assert.Equal(3, all.TotalCount); Assert.Null(all.Items.Single(x => x.BusinessNeedId == legacy.BusinessNeedId).ProductCategory);
        Assert.Empty((await store.SearchAsync(filter with { TenantId = Guid.NewGuid() }, caller, default)).Items);
    }

    [Fact]
    public async Task Seed_is_idempotent_by_code()
    {
        await using var db = fixture.Open(); var migrator = db.GetService<IMigrator>();
        // The historical seed belongs to its original schema, before child order became nullable.
        await migrator.MigrateAsync("20261111095811_AddProductCategory");
        try {
        var before = await db.ProductCategories.CountAsync();
        var seed = new AddProductCategory().UpOperations.OfType<SqlOperation>().Single(x => x.Sql.Contains("INSERT INTO public.\"ProductCategory\""));
        await db.Database.ExecuteSqlRawAsync(seed.Sql);
        Assert.Equal(before, await db.ProductCategories.CountAsync());
        Assert.Equal(10, await db.ProductCategories.CountAsync(x => x.ParentId == null && !x.Code.StartsWith("TEST_")));
        } finally { await migrator.MigrateAsync(); }
    }

    [Fact]
    public async Task Migration_roundtrip_keeps_legacy_posts_uncategorized()
    {
        await using var db = fixture.Open(); var migrator = db.GetService<IMigrator>();
        var previous = db.Database.GetMigrations().TakeWhile(x => x != "20261111095811_AddProductCategory").Last();
        await migrator.MigrateAsync(previous);
        var id = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO public.\"BusinessNeed\" (\"BusinessNeedId\", \"CompanyId\", \"CreatedByAccountId\", \"Title\", \"Description\", \"NeedType\", \"Status\", \"CreatedAt\", \"UpdatedAt\") VALUES ({id}, {Guid.NewGuid()}, {Guid.NewGuid()}, 'Legacy', 'Legacy product', 'SELL', 'DRAFT', {Now}, {Now})");
        await migrator.MigrateAsync();
        Assert.Null((await db.BusinessNeeds.AsNoTracking().SingleAsync(x => x.BusinessNeedId == id)).ProductCategoryId);
        Assert.Equal(37, await db.ProductCategories.CountAsync(x => x.ParentId != null));
    }

    [Fact]
    public async Task Group_order_migration_preserves_custom_root_order_clears_leaves_and_rolls_back()
    {
        await using var db = fixture.Open(); var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261111095811_AddProductCategory");
        await db.Database.ExecuteSqlRawAsync("UPDATE public.\"ProductCategory\" SET \"SortOrder\" = 1 WHERE \"Code\" = 'LOGISTICS';");
        var before = await db.ProductCategories.AsNoTracking().Where(x => x.ParentId == null).ToDictionaryAsync(x => x.ProductCategoryId, x => x.SortOrder);
        await migrator.MigrateAsync();
        var after = await db.ProductCategories.AsNoTracking().Where(x => x.ParentId == null).ToDictionaryAsync(x => x.ProductCategoryId, x => x.SortOrder);
        Assert.Equal(before.OrderBy(x => x.Key), after.OrderBy(x => x.Key));
        Assert.Equal(1, await db.ProductCategories.Where(x => x.Code == "LOGISTICS").Select(x => x.SortOrder).SingleAsync());
        Assert.False(await db.ProductCategories.AnyAsync(x => x.ParentId != null && x.SortOrder != null));
        await migrator.MigrateAsync("20261111095811_AddProductCategory");
        Assert.False(await db.ProductCategories.AnyAsync(x => x.SortOrder == null));
        Assert.False(await db.ProductCategories.AnyAsync(x => x.ParentId != null && x.SortOrder != 0));
        Assert.Equal(1, await db.ProductCategories.Where(x => x.Code == "LOGISTICS").Select(x => x.SortOrder).SingleAsync());
        await migrator.MigrateAsync();
        Assert.False(await db.ProductCategories.AnyAsync(x => x.ParentId != null && x.SortOrder != null));
    }

    [Fact]
    public async Task Database_rejects_root_without_order_and_leaf_with_order()
    {
        await using var read = fixture.Open();
        var parent = await read.ProductCategories.AsNoTracking().FirstAsync(x => x.ParentId == null);
        foreach (var order in new int?[] { null, -1 }) {
            var root = ProductCategoryRules.Create(Code(), Code(), null, 0, true, Now); root.SortOrder = order;
            await using var db = fixture.Open(); db.ProductCategories.Add(root);
            await ProductCategoryDbFixture.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        }
        foreach (var order in new[] { 0, 1, -1 }) {
            var leaf = ProductCategoryRules.Create(Code(), Code(), parent.ProductCategoryId, null, true, Now); leaf.SortOrder = order;
            await using var db = fixture.Open(); db.ProductCategories.Add(leaf);
            await ProductCategoryDbFixture.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        }
    }

    [Fact]
    public async Task Admin_and_active_catalog_keep_groups_together_and_sort_leaves_by_name()
    {
        await using var db = fixture.Open(); var store = new ProductCategoryStore(db); var prefix = Code();
        var last = await store.SaveAsync(null, new(prefix+"_A", prefix+" Zebra", SortOrder: 90), Now, default);
        var first = await store.SaveAsync(null, new(prefix+"_B", prefix+" Logistics", SortOrder: 1), Now, default);
        var tied = await store.SaveAsync(null, new(prefix+"_C", prefix+" Alpha", SortOrder: 90), Now, default);
        var rice = await store.SaveAsync(null, new(prefix+"_D", "Rice", last.ProductCategoryId), Now, default);
        var coffee = await store.SaveAsync(null, new(prefix+"_Z", "Coffee", last.ProductCategoryId), Now, default);
        var expected = new[] {first.ProductCategoryId, tied.ProductCategoryId, last.ProductCategoryId, coffee.ProductCategoryId, rice.ProductCategoryId};
        var page = await store.ListAsync(prefix, null, null, false, 1, 100, default);
        Assert.Equal(expected, page.Items.Select(x => x.ProductCategoryId));
        Assert.Equal(expected, (await store.ActiveTreeAsync(default)).Where(x => x.Code.StartsWith(prefix)).Select(x => x.ProductCategoryId));
    }
}
