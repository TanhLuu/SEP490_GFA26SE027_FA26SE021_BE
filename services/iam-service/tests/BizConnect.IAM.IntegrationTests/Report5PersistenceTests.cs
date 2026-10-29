using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
namespace BizConnect.IAM.IntegrationTests;

public sealed class Report5PersistenceTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private static Account Account(string email) => new() { AccountId = Guid.NewGuid(), Email = email, DisplayName = "Kiểm thử", Status = AccountStatus.ACTIVE, CreationSource = AccountCreationSource.SELF_REGISTRATION, EmailVerifiedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow, StatusChangedAt = DateTimeOffset.UtcNow };
    [Fact(DisplayName = "IT-IAM-001: PostgreSQL expression index prevents email duplicates differing only by case")]
    public async Task Duplicate_normalized_email_is_rejected()
    {
        var email = "r5" + Guid.NewGuid().ToString("N") + "@example.test";
        await using (var db = fixture.Open()) { db.Add(Account(email)); await db.SaveChangesAsync(); }
        await using var duplicate = fixture.Open(); duplicate.Add(Account(email.ToUpperInvariant())); await Report5Fixture.Reject(() => duplicate.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
    }
    [Fact(DisplayName = "IT-IAM-002: Account administration cannot overwrite a concurrent persisted account version")]
    public async Task Stale_account_version_fails()
    {
        await using var first = fixture.Open(); var account = Account(Guid.NewGuid() + "@example.test"); first.Add(account); await first.SaveChangesAsync();
        await using var second = fixture.Open(); var stale = await second.Accounts.SingleAsync(x => x.AccountId == account.AccountId);
        account.DisplayName = "Thông tin mới"; await first.SaveChangesAsync(); stale.DisplayName = "Thông tin cũ";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }
    [Fact(DisplayName = "IT-IAM-003: Missing credentials cannot read self account or administrative account API")]
    public async Task Api_requires_authentication()
    { await using var api = fixture.Api(); await api.AssertAnonymousDenied("/api/accounts/me", "/api/admin/accounts"); }
}
