using System.Text.Json;
using BizConnect.IAM.Application.Features.Administration.Commands.ProvisionAdministrator;
using BizConnect.IAM.Application.Features.Authorization.Commands.CompanyOwnerAccess;
using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Common;
using BizConnect.IAM.IntegrationTests.Fixtures;
using BizConnect.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Features.Authorization;

public sealed class AccessCommandRetentionTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task RecordOfWhoAdministersAnAssociation_OutlivesTheMessageCleanUp()
    {
        string[] kept = [ProvisionAdministratorCommandHandler.EventType, PlatformTenantAccessCommandHandler.EventType, CompanyOwnerAccessCommandHandler.EventType];
        var processed = DateTimeOffset.UtcNow.AddDays(-400);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAMDbContext>();
        db.InboxMessages.AddRange(kept.Append("another.command.v1").Select(type => new InboxMessage
        {
            EventId = Guid.NewGuid(), EventType = type, ProducerService = "integration", AggregateType = "Tenant", AggregateId = Guid.NewGuid(), PayloadVersion = 1,
            Payload = JsonDocument.Parse("{}"), OccurredAt = processed, ReceivedAt = processed, ProcessedAt = processed, Status = InboxMessageStatus.PROCESSED
        }));
        await db.SaveChangesAsync();

        var removed = await scope.ServiceProvider.GetRequiredService<IntegrationRetentionService<IAMDbContext>>().PurgeAsync(default);

        Assert.Equal(1, removed.Inbox);
        Assert.Equal(kept.Order(), (await db.InboxMessages.AsNoTracking().Select(x => x.EventType).ToArrayAsync()).Order());
    }
}
