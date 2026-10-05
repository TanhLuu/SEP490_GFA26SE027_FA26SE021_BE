using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class OutboxPersistenceCharacterizationTests
{
    private static readonly DateTimeOffset Now = new(2027, 8, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task TransientSchedule_SurvivesFreshScope_AndUsesFailureTimeRatherThanCreationTime()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var id = await Seed(factory);
        var options = factory.Services.GetRequiredService<IOptions<OutboxProcessorOptions>>().Value;
        factory.IamTenantAccess.Available = false;
        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.Equal(1, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default)).Failed);
        var failed = await Read(factory, id);
        Assert.Equal(OutboxMessageStatus.FAILED, failed.Status);
        Assert.Equal(1, failed.RetryCount);
        Assert.Equal(Now.AddSeconds(options.BaseRetryDelaySeconds), failed.NextAttemptAt);
        Assert.Equal(Now.AddDays(-1), failed.OccurredAt);
        Assert.Null(failed.PublishedAt);
        Assert.NotNull(failed.LastError);
        Assert.Null(failed.ClaimToken);
        Assert.Null(failed.LeaseUntil);

        factory.IamTenantAccess.Available = true;
        factory.Clock.SetUtcNow(failed.NextAttemptAt!.Value.AddTicks(-1));
        Assert.Empty(await Due(factory, options.MaxRetryCount));
        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.Equal(0, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default)).Attempted);
        factory.Clock.SetUtcNow(failed.NextAttemptAt.Value);
        Assert.Equal(id, Assert.Single(await Due(factory, options.MaxRetryCount)).EventId);
        // The probe now owns a lease; simulate its abandonment before a new dispatcher can reclaim.
        factory.Clock.SetUtcNow(factory.Clock.GetUtcNow().AddSeconds(30));
        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.Equal(1, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default)).Published);
        var published = await Read(factory, id);
        Assert.Equal(OutboxMessageStatus.PUBLISHED, published.Status);
        Assert.Equal(factory.Clock.GetUtcNow(), published.PublishedAt);
        Assert.Null(published.NextAttemptAt);
        Assert.Null(published.LastError);
        Assert.Null(published.ClaimToken);
        Assert.Null(published.LeaseUntil);
        Assert.Equal(1, published.RetryCount);
    }

    [Fact]
    public async Task TerminalBusinessFailure_SurvivesFreshScope_AndHigherRetryLimitNeverReenablesIt()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var id = await Seed(factory);
        factory.IamTenantAccess.RejectionCode = "ROLE_ALREADY_ASSIGNED";
        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.Equal(1, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default)).Failed);
        var failed = await Read(factory, id);
        Assert.Equal(OutboxMessageStatus.FAILED, failed.Status);
        Assert.Equal(1, failed.RetryCount);
        Assert.Null(failed.NextAttemptAt);
        Assert.Null(failed.PublishedAt);
        Assert.Contains("ROLE_ALREADY_ASSIGNED", failed.LastError);
        Assert.Null(failed.ClaimToken);
        Assert.Null(failed.LeaseUntil);

        factory.IamTenantAccess.RejectionCode = null;
        factory.Clock.SetUtcNow(Now.AddYears(1));
        Assert.Empty(await Due(factory, 100));
        await using (var scope = factory.Services.CreateAsyncScope())
            Assert.Equal(0, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default)).Attempted);
        var retained = await Read(factory, id);
        Assert.Equal(OutboxMessageStatus.FAILED, retained.Status);
        Assert.Equal(1, retained.RetryCount);
        Assert.Null(retained.NextAttemptAt);
        Assert.Null(retained.PublishedAt);
        Assert.Equal(failed.LastError, retained.LastError);
    }

    [Fact]
    public async Task ExhaustedTransient_IsRetained_AndHigherLimitCanReenableItOnlyWhenDue()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var id = await Seed(factory);
        var options = factory.Services.GetRequiredService<IOptions<OutboxProcessorOptions>>().Value;
        factory.IamTenantAccess.Available = false;
        DateTimeOffset? nextAttemptAt = null;
        for (var attempt = 1; attempt <= options.MaxRetryCount; attempt++)
        {
            if (nextAttemptAt.HasValue) factory.Clock.SetUtcNow(nextAttemptAt.Value);
            var failedAt = factory.Clock.GetUtcNow();
            await using (var scope = factory.Services.CreateAsyncScope())
                Assert.Equal(1, (await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default)).Failed);
            var failed = await Read(factory, id);
            Assert.Equal(attempt, failed.RetryCount);
            Assert.Null(failed.ClaimToken);
            Assert.Null(failed.LeaseUntil);
            Assert.Equal(OutboxMessageStatus.FAILED, failed.Status);
            var delay = Math.Min(options.BaseRetryDelaySeconds * Math.Pow(2, Math.Min(attempt - 1, 20)), options.MaxRetryDelaySeconds);
            Assert.Equal(failedAt.AddSeconds(delay), failed.NextAttemptAt);
            nextAttemptAt = failed.NextAttemptAt;
        }

        factory.Clock.SetUtcNow(nextAttemptAt!.Value.AddTicks(-1));
        Assert.Empty(await Due(factory, options.MaxRetryCount + 1));
        factory.Clock.SetUtcNow(nextAttemptAt.Value);
        Assert.Empty(await Due(factory, options.MaxRetryCount));
        // ClaimDue receives the configured limit on every call; unlike FAILED/null, this row can be reenabled.
        Assert.Equal(id, Assert.Single(await Due(factory, options.MaxRetryCount + 1)).EventId);
        var retained = await Read(factory, id);
        Assert.Equal(OutboxMessageStatus.FAILED, retained.Status);
        Assert.Equal(options.MaxRetryCount, retained.RetryCount);
        Assert.Equal(nextAttemptAt, retained.NextAttemptAt);
        Assert.Null(retained.PublishedAt);
        Assert.NotNull(retained.LastError);
    }

    private static async Task<Guid> Seed(PlatformTenantWebApplicationFactory factory)
    {
        factory.Clock.SetUtcNow(Now);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var message = AssociationAdminAccessRequest.Create(IntegrationEventTypes.AssociationAdminAccessPreparationRequested,
            Guid.NewGuid(), Guid.NewGuid(), Now.AddDays(-1));
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();
        Assert.Equal(OutboxMessageStatus.PENDING, message.Status);
        Assert.Equal(0, message.RetryCount);
        Assert.Null(message.NextAttemptAt);
        return message.EventId;
    }

    private static async Task<OutboxMessage> Read(PlatformTenantWebApplicationFactory factory, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>().OutboxMessages.AsNoTracking().SingleAsync(m => m.EventId == id);
    }

    private static async Task<IReadOnlyList<OutboxMessage>> Due(PlatformTenantWebApplicationFactory factory, int configuredLimit)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOutboxMessageRepository>().ClaimDueAsync(factory.Clock.GetUtcNow(), 20, configuredLimit, TimeSpan.FromSeconds(30), default);
    }
}
