using BizConnect.Persistence;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.IntegrationTests.Common;
using BizConnect.PlatformTenant.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests.Features.Onboarding;

public sealed class MessageRetentionTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task AnAssociationThatPaysWeeksLater_IsStillReadyForActivation()
    {
        var tenant = await SeedTenantAsync(TenantStatus.PROVISIONING);
        var published = DateTimeOffset.UtcNow.AddDays(-60);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        foreach (var type in new[] { IntegrationEventTypes.AssociationAdminAccessPreparationRequested, SubscriptionInvoiceRequest.EventType, "platform.test.finished.v1" })
        {
            var message = OutboxMessageRules.Create(Guid.NewGuid(), type, "Tenant", tenant.TenantId, 1, "{}", published);
            message.Status = OutboxMessageStatus.PUBLISHED; message.PublishedAt = published;
            db.OutboxMessages.Add(message);
        }
        await db.SaveChangesAsync();

        var removed = await scope.ServiceProvider.GetRequiredService<IntegrationRetentionService<PlatformTenantDbContext>>().PurgeAsync(default);

        Assert.Equal(1, removed.Outbox);
        Assert.Equal(new[] { IntegrationEventTypes.AssociationAdminAccessPreparationRequested, SubscriptionInvoiceRequest.EventType }.Order(),
            (await db.OutboxMessages.AsNoTracking().Select(x => x.EventType).ToArrayAsync()).Order());
        Assert.Equal([tenant.TenantId], await scope.ServiceProvider.GetRequiredService<IProvisioningMaintenanceStore>().ReadyAsync(default));
    }
}
