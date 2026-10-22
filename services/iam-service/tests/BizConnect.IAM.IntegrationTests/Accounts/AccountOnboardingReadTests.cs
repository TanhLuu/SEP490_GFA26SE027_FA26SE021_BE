using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Accounts;

// Existing public schema only: no fixture, migration, seed or test-data writes.
public sealed class AccountOnboardingReadTests
{
    [Fact]
    public async Task Existing_accounts_resolve_onboarding_identity_in_a_read_only_transaction()
    {
        var connection = Environment.GetEnvironmentVariable("IAM_READONLY_DB_CONNECTION")
            ?? throw new InvalidOperationException("Set IAM_READONLY_DB_CONNECTION for this read-only integration check.");
        // Rows of that database are protected with its PersonalData:* key ring, supplied like the connection (environment).
        var keyRing = Environment.GetEnvironmentVariables().Keys.Cast<string>().Where(k => k.StartsWith("PersonalData__", StringComparison.Ordinal))
            .ToDictionary(k => k.Replace("__", ":"), k => Environment.GetEnvironmentVariable(k));
        BizConnect.Protection.PersonalData.Configure(Microsoft.Extensions.Configuration.MemoryConfigurationBuilderExtensions
            .AddInMemoryCollection(new Microsoft.Extensions.Configuration.ConfigurationBuilder(), keyRing).Build());
        var settings = new NpgsqlConnectionStringBuilder(connection) { SearchPath = "public",
            Options = "-c default_transaction_read_only=on" };
        Assert.Equal("iam_db", settings.Database);
        await using var db = new IAMDbContext(new DbContextOptionsBuilder<IAMDbContext>()
            .UseNpgsql(settings.ConnectionString).Options);
        await using var tx = await db.Database.BeginTransactionAsync();
        var readOnly = await db.Database.SqlQueryRaw<string>("SHOW transaction_read_only").ToListAsync();
        Assert.Equal("on", Assert.Single(readOnly));
        var accounts = await db.Accounts.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(100).ToArrayAsync();
        Assert.NotEmpty(accounts);
        var evidence = await db.InboxMessages.AsNoTracking().Where(x =>
            x.EventType == "platform.association-administrator-created.v1"
            && x.ProducerService == "platform-tenant-service" && x.PayloadVersion == 1
            && x.AggregateType == "Tenant" && x.Status == InboxMessageStatus.PROCESSED).ToArrayAsync();
        var administrators = evidence.Select(x => x.Payload.RootElement.GetProperty("AccountId").GetGuid()).ToHashSet();
        var service = new AccountLifecycleService(new AccountLifecycleStore(db), null!, null!, null!, null!, null!, TimeProvider.System);
        foreach (var account in accounts)
        {
            var expected = account.CreationSource == AccountCreationSource.SELF_REGISTRATION ? "BUSINESS_OWNER"
                : account.CreationSource == AccountCreationSource.INVITATION && administrators.Contains(account.AccountId)
                    ? "ASSOCIATION_ADMIN" : null;
            Assert.Equal(expected, (await service.GetMyProfileAsync(account.AccountId)).OnboardingRole);
        }
        Assert.False(db.ChangeTracker.HasChanges());
        await tx.RollbackAsync();
    }
}
