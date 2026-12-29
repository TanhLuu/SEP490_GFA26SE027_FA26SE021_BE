using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Notification.Infrastructure.Persistence.Seeding;
using BizConnect.Notification.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace BizConnect.Notification.IntegrationTests.Features.InAppNotifications;

/// <summary>An inbox opens only the schemas of the associations that have notified the account. Another association's
/// schema is dropped while it is still registered, so any read that opens it fails.</summary>
[Collection(TestCollection.Name)]
public sealed class AccountTenantIndexTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private readonly Guid first = Guid.NewGuid(), second = Guid.NewGuid(), unrelated = Guid.NewGuid();
    private readonly Guid account = Guid.NewGuid(), stranger = Guid.NewGuid();
    private IntegrationWebApplicationFactory factory = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        factory = new(fixture);
        await UseAsync<NotificationSeedService, int>(async x => { await x.SeedAsync(); return 0; });
        foreach (var tenant in new[] { first, second, unrelated }) await ProvisionAsync(tenant);
    }

    public async Task DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task AnInboxSpansThePlatformAndTheAssociationsOfTheAccount()
    {
        await NotifyAsync(null, account);
        await NotifyAsync(first, account, stranger);
        await NotifyAsync(first, account);
        await NotifyAsync(second, account);
        await NotifyAsync(unrelated, stranger);
        await SqlAsync($"DROP SCHEMA {TenantSchemaNames.Quote(TenantSchemaNames.For(unrelated))} CASCADE");

        var page = await StoreAsync(x => x.ListAsync(account, false, 1, 20, default));
        Assert.Equal((4, 4, 4), (page.Total, page.UnreadCount, page.Items.Count));
        Assert.Equal(new Guid?[] { null, first, second }.Order(), page.Items.Select(x => x.TenantId).Distinct().Order());

        var one = page.Items.First(x => x.TenantId == second);
        Assert.NotNull(await StoreAsync(x => x.GetAsync(account, one.NotificationId, default)));
        Assert.True(await StoreAsync(x => x.MarkReadAsync(account, one.NotificationId, DateTimeOffset.UtcNow, default)));
        Assert.Equal(3, await StoreAsync(x => x.UnreadCountAsync(account, default)));
        Assert.Equal(3, await StoreAsync(x => x.MarkAllReadAsync(account, DateTimeOffset.UtcNow.AddMinutes(1), default)));
        Assert.Equal(4, await StoreAsync(x => x.DeleteAllAsync(account, DateTimeOffset.UtcNow.AddMinutes(1), default)));
        Assert.Equal(0, (await StoreAsync(x => x.ListAsync(account, false, 1, 20, default))).Total);
    }

    /// <summary>A schema made before the index: its history lacks the migration and its rows are not listed.</summary>
    [Fact]
    public async Task UpgradingAnAssociationListsTheAccountsItAlreadyNotified()
    {
        using (TenantData.ForTenant(first))
            await SqlAsync(AccountTenants.Index.DetachSql(AccountTenants.Table)
                + "DELETE FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" = '20261230020010_IndexAccountTenants';");
        await NotifyAsync(first, account);
        Assert.Equal(0, await StoreAsync(x => x.UnreadCountAsync(account, default)));

        await ProvisionAsync(first);
        await NotifyAsync(first, account);

        Assert.Equal(2, await StoreAsync(x => x.UnreadCountAsync(account, default)));
    }

    /// <summary>Two notices reach the same new accounts at once: neither is lost and each account is listed once.</summary>
    [Fact]
    public async Task ConcurrentFirstNoticesAreBothDelivered()
    {
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => NotifyAsync(first, account)));

        Assert.Equal(8, await StoreAsync(x => x.UnreadCountAsync(account, default)));
    }

    [Fact]
    public async Task AnAssociationCannotReadOrAddEntriesOfAnother()
    {
        await NotifyAsync(second, account);
        using var data = TenantData.ForTenant(first);

        Assert.Equal(0, await UseAsync<NotificationDbContext, int>(db =>
            db.Database.SqlQueryRaw<int>($"SELECT count(*)::int AS \"Value\" FROM {AccountTenants.Index.Table}").SingleAsync()));
        var refused = await Assert.ThrowsAsync<PostgresException>(() =>
            SqlAsync($"INSERT INTO {AccountTenants.Index.Table} VALUES ('{account}', '{second}')"));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
    }

    private async Task ProvisionAsync(Guid tenant) => await UseAsync<TenantSchemaProvisioner, TenantSchemaState>(x => x.EnsureAsync(tenant, default));

    private Task<(InAppNotificationResult, IReadOnlyList<CreatedInAppNotification>)> NotifyAsync(Guid? tenant, params Guid[] accounts) =>
        StoreAsync(x => x.CreateAsync("community-event-service",
            new InAppNotificationRequest(Guid.NewGuid(), "ASSOCIATION_NOTICE", tenant, "Thông báo", "Nội dung", null, null, accounts), DateTimeOffset.UtcNow, default));

    private Task<int> SqlAsync(string sql) => UseAsync<NotificationDbContext, int>(db => db.Database.ExecuteSqlRawAsync(sql));
    private Task<T> StoreAsync<T>(Func<IInAppNotificationStore, Task<T>> use) => UseAsync(use);

    private async Task<TResult> UseAsync<TService, TResult>(Func<TService, Task<TResult>> use) where TService : notnull
    {
        using var scope = factory.Services.CreateScope();
        return await use(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
