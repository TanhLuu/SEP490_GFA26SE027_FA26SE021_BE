using System.Text.Json;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace BizConnect.IAM.IntegrationTests;

public sealed class AccountLockMigrationTests(IamDatabase fixture) : IClassFixture<IamDatabase>
{
    [Fact(DisplayName = "IT-IAM-014: Upgrade folds disabled accounts into locked accounts without changing verification or historical events")]
    public async Task MergeKeepsAccountsLockedAndPreservesHistory()
    {
        await using var db = fixture.Open();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261113105104_KeepAccountEventsAsRecord");
        var now = DateTimeOffset.UtcNow;
        Account Account(AccountStatus status, bool verified) => new()
        {
            AccountId = Guid.NewGuid(), Email = Guid.NewGuid().ToString("N") + "@example.test", DisplayName = "Migration fixture",
            Status = status, EmailVerifiedAt = verified ? now : null, CreationSource = AccountCreationSource.SELF_REGISTRATION,
            CreatedAt = now, UpdatedAt = now, StatusChangedAt = now, StatusReason = "Original reason"
        };
        var active = Account(AccountStatus.ACTIVE, true);
        var pending = Account(AccountStatus.PENDING_VERIFICATION, false);
        var locked = Account(AccountStatus.SUSPENDED, true);
        var disabled = Account(AccountStatus.ACTIVE, false);
        var legacyEvent = new OutboxMessage
        {
            EventId = Guid.NewGuid(), EventType = "AccountDeactivated", AggregateType = "Account", AggregateId = disabled.AccountId,
            PayloadVersion = 1, OccurredAt = now,
            Payload = JsonSerializer.SerializeToDocument(new { reason = "Original reason", change = new { previousStatus = "ACTIVE", status = "DEACTIVATED" } })
        };
        db.AddRange(active, pending, locked, disabled, legacyEvent);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE account SET status = 'DEACTIVATED' WHERE account_id = {disabled.AccountId}");
        db.ChangeTracker.Clear();

        await migrator.MigrateAsync();

        var rows = await db.Accounts.AsNoTracking().ToDictionaryAsync(x => x.AccountId);
        Assert.Equal(4, rows.Count);
        Assert.Equal(AccountStatus.ACTIVE, rows[active.AccountId].Status);
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, rows[pending.AccountId].Status);
        Assert.Equal(AccountStatus.SUSPENDED, rows[locked.AccountId].Status);
        Assert.Equal(AccountStatus.SUSPENDED, rows[disabled.AccountId].Status);
        Assert.Null(rows[disabled.AccountId].EmailVerifiedAt);
        Assert.Equal("Original reason", rows[disabled.AccountId].StatusReason);
        Assert.Equal(1, rows[disabled.AccountId].Version);
        var history = Assert.Single((await new AccountAdministrationStore(db).StatusHistoryAsync(disabled.AccountId, 10, default))!);
        Assert.Equal("AccountDeactivated", history.Action);
        Assert.Equal("DEACTIVATED", history.Status);
        Assert.Equal("Original reason", history.Reason);
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE account SET status = 'DEACTIVATED' WHERE account_id = {disabled.AccountId}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.False(db.Database.HasPendingModelChanges());

        // Downgrade restores the old constraint, not an invented original disabled state.
        await migrator.MigrateAsync("20261113105104_KeepAccountEventsAsRecord");
        Assert.Equal(AccountStatus.SUSPENDED, (await db.Accounts.AsNoTracking().SingleAsync(x => x.AccountId == disabled.AccountId)).Status);
        await migrator.MigrateAsync();
        Assert.Equal(1, (await db.Accounts.AsNoTracking().SingleAsync(x => x.AccountId == disabled.AccountId)).Version);
    }
}
