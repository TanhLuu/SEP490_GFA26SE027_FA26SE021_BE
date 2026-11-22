using System.Text.Json;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.Messaging;

public sealed class MemberBenefitReleaseQueue(IServiceScopeFactory scopes) : IMemberBenefitReleaseQueue
{
    public const string EventType = "membership.benefit.release.v1";
    public async Task EnqueueAsync(MemberBenefitRequest request, CancellationToken ct)
    {
        using var scope = scopes.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
        db.Outbox.Add(new OutboxMessage { EventId = Guid.NewGuid(), EventType = EventType,
            AggregateType = "MembershipBenefit", AggregateId = request.CompanyId, PayloadVersion = 1,
            Payload = JsonSerializer.Serialize(request), OccurredAt = DateTimeOffset.UtcNow, Status = OutboxStatus.PENDING });
        await db.SaveChangesAsync(ct);
    }
}
public sealed class MemberBenefitReleaseWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<MemberBenefitReleaseWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue<bool>("MembershipBenefits:ReleaseWorkerEnabled")) return;
        var seconds = config.GetValue<int>("MembershipBenefits:ReleasePollSeconds");
        var batch = config.GetValue<int>("MembershipBenefits:ReleaseBatchSize");
        if (seconds <= 0 || batch <= 0) throw new InvalidOperationException("MembershipBenefits release worker limits are required.");
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopes.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
                    var client = scope.ServiceProvider.GetRequiredService<IMemberBenefitBoundary>();
                    var rows = await db.Outbox.Where(x => x.EventType == MemberBenefitReleaseQueue.EventType && x.Status == OutboxStatus.PENDING)
                        .OrderBy(x => x.OccurredAt).Take(batch).ToArrayAsync(stoppingToken);
                    foreach (var row in rows)
                    {
                        var request = JsonSerializer.Deserialize<MemberBenefitRequest>(row.Payload)
                            ?? throw new InvalidOperationException("Invalid benefit release envelope.");
                        await client.ReleaseAsync(request, stoppingToken); row.Status = OutboxStatus.PUBLISHED; row.PublishedAt = DateTimeOffset.UtcNow;
                        await db.SaveChangesAsync(stoppingToken);
                    }
                }
                catch (Exception error) when (error is not OperationCanceledException)
                { logger.LogWarning("Membership benefit background synchronization deferred: {Message}", error.Message); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
    }
}
