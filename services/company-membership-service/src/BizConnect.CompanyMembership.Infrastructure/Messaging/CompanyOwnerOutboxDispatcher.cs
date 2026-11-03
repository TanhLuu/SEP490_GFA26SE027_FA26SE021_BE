using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.CompanyOwnership.Commands.DispatchCompanyOwnerOutbox;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
public sealed class CompanyOwnerOutboxDispatcher(CompanyMembershipDbContext db, IIamCompanyOwnerClient iam, TimeProvider clock) : ICompanyOwnerOutboxPublisher
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record Approval(Guid RegistrationId, Guid CompanyId, Guid ApplicantAccountId, DateTimeOffset ApprovedAt, long? LifecycleVersion);
    public async Task<bool> DispatchOneAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        OutboxMessage? message;
        // One short claim transaction; no transaction or lock is held over the HTTP request.
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            message = await db.OutboxMessages.FromSqlInterpolated($"""
                SELECT * FROM public."OutboxMessage" WHERE event_type = 'BusinessRegistrationApproved'
                AND (status = 'PENDING' OR (status = 'FAILED' AND next_attempt_at <= {now}))
                AND (lease_until IS NULL OR lease_until <= {now})
                ORDER BY occurred_at, event_id LIMIT 1 FOR UPDATE SKIP LOCKED
                """).SingleOrDefaultAsync(ct);
            if (message is null)
                return false;
            message.ClaimToken = Guid.NewGuid();
            message.LeaseUntil = now.AddSeconds(60);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        var claim = message.ClaimToken;
        string? error = null;
        var terminal = false;
        try
        {
            if (message.PayloadVersion != 1 || message.AggregateType != "BusinessRegistration")
                throw new BusinessException(400, "INVALID_OWNER_EVIDENCE");
            var approval = JsonSerializer.Deserialize<Approval>(message.Payload, Json) ?? throw new BusinessException(400, "INVALID_OWNER_EVIDENCE");
            var registration = await db.BusinessRegistrations.AsNoTracking().SingleOrDefaultAsync(x => x.RegistrationId == approval.RegistrationId, ct);
            var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == approval.CompanyId, ct);
            static DateTimeOffset Precision(DateTimeOffset value) => new(value.Ticks - value.Ticks % 10, value.Offset);
            if (message.AggregateId != approval.RegistrationId || approval.ApplicantAccountId == Guid.Empty || registration?.Status != BusinessRegistrationStatus.APPROVED || registration.CompanyId != approval.CompanyId || registration.ApplicantAccountId != approval.ApplicantAccountId || registration.ReviewedAt is null || company?.Status != CompanyStatus.ACTIVE || company.VerifiedAt is null || Precision(company.VerifiedAt.Value) != Precision(approval.ApprovedAt) || Precision(registration.ReviewedAt.Value) != Precision(approval.ApprovedAt))
                throw new BusinessException(400, "INVALID_OWNER_EVIDENCE");
            // Older baseline approvals already carry all owner identity evidence. Capture a durable
            // version once before their first delivery; retries must never derive a new command.
            if (approval.LifecycleVersion is null)
            {
                approval = approval with
                {
                    LifecycleVersion = company.Version
                };
                var upgradedPayload = JsonSerializer.Serialize(approval, Json);
                var upgradeTime = clock.GetUtcNow();
                var upgraded = await db.OutboxMessages.Where(x => x.EventId == message.EventId && x.ClaimToken == claim && x.LeaseUntil > upgradeTime).ExecuteUpdateAsync(set => set.SetProperty(x => x.Payload, upgradedPayload), ct);
                if (upgraded == 0)
                    return true;
            }

            if (approval.LifecycleVersion < 1 || approval.LifecycleVersion > company.Version)
                throw new BusinessException(400, "INVALID_OWNER_EVIDENCE");
            if (message.LeaseUntil <= clock.GetUtcNow().AddSeconds(15))
                return true;
            await iam.ExecuteAsync(new(message.EventId, approval.ApplicantAccountId, approval.CompanyId, approval.LifecycleVersion.Value), ct);
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (BusinessException failure)
        {
            error = failure.Code;
            terminal = failure.Status == 400;
        }
        catch (JsonException)
        {
            error = "INVALID_OWNER_EVIDENCE";
            terminal = true;
        }
        catch (Exception)
        {
            error = "OWNER_DELIVERY_FAILED";
        }

        // Compare ownership after I/O. A restarted worker may already own an expired lease.
        var doneAt = clock.GetUtcNow();
        var rows = db.OutboxMessages.Where(x => x.EventId == message.EventId && x.ClaimToken == claim && x.LeaseUntil > doneAt);
        if (error is null)
            await rows.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, OutboxStatus.PUBLISHED).SetProperty(x => x.PublishedAt, doneAt).SetProperty(x => x.LastError, (string? )null).SetProperty(x => x.NextAttemptAt, (DateTimeOffset? )null).SetProperty(x => x.ClaimToken, (Guid? )null).SetProperty(x => x.LeaseUntil, (DateTimeOffset? )null), ct);
        else
        {
            DateTimeOffset? next = terminal ? null : doneAt.AddSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Min(message.RetryCount, 6))));
            await rows.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, OutboxStatus.FAILED).SetProperty(x => x.RetryCount, x => x.RetryCount + 1).SetProperty(x => x.LastError, error).SetProperty(x => x.NextAttemptAt, next).SetProperty(x => x.ClaimToken, (Guid? )null).SetProperty(x => x.LeaseUntil, (DateTimeOffset? )null), ct);
        }

        db.ChangeTracker.Clear();
        return true;
    }
}

public sealed class CompanyOwnerOutboxWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<CompanyOwnerOutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue<bool>("IamOwnerProvisioning:Enabled"))
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // A fresh scope also prevents failed EF state from leaking into the next attempt.
                for (var i = 0; i < 20; i++)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    if (!await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.CompanyOwnership.Commands.DispatchCompanyOwnerOutbox.DispatchCompanyOwnerOutboxCommand(), stoppingToken))
                        break;
                }
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Company owner outbox cycle failed; durable delivery will retry.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}
