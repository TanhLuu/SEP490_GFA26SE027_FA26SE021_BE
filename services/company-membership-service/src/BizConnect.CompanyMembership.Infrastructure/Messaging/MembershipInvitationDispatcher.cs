using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BizConnect.Tenancy;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DispatchInvitationOutbox;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Rules;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
/// <summary>Tells every owner of the invited company about the invitation in the app (bell and Android push); no e-mail is sent.</summary>
public sealed class MembershipInvitationDispatcher(CompanyMembershipDbContext db, ICompanyOwnerLookup owners, IMembershipNotificationSender sender, IAssociationNameLookup associations, TimeProvider clock, TenantFanOut tenants) : IMembershipInvitationDelivery, IInvitationOutboxPublisher
{
    public async Task DeliverAsync(Guid invitationId, CancellationToken ct) => await DispatchOneAsync(ct, invitationId);
    public async Task<bool> DispatchOneAsync(CancellationToken ct, Guid? invitationId = null)
    {
        var now = clock.GetUtcNow();
        OutboxMessage? message;
        // One short claim transaction; no transaction or lock is held over the HTTP request.
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            message = await db.OutboxMessages.FromSqlInterpolated($"""
                SELECT * FROM public."OutboxMessage" WHERE event_type = 'company.membership.invitation_email_requested.v1'
                AND (CAST({invitationId} AS uuid) IS NULL OR aggregate_id = CAST({invitationId} AS uuid))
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
            if (message.PayloadVersion != 1 || message.AggregateType != "MembershipInvitation" || message.AggregateId is not { } id)
                throw new BusinessException(400, "INVALID_INVITATION_NOTICE");
            // The invitation lives with its association; read it there.
            using var association = TenantData.ForTenantOrCurrent(await tenants.MessageTenantAsync(message.Payload, token => db.MembershipInvitations.AnyAsync(x => x.InvitationId == id, token), ct));
            var invitation = await db.MembershipInvitations.AsNoTracking().SingleOrDefaultAsync(x => x.InvitationId == id, ct);
            var company = invitation is null ? null : await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == invitation.CompanyId, ct);
            if (invitation is null || company is null)
                throw new BusinessException(400, "INVALID_INVITATION_NOTICE");
            if (await StillOpenAsync(id, ct))
            {
                var recipients = await owners.LookupAsync(invitation.TenantId, [company.CompanyId], ct);
                Rules.Require(recipients.Count > 0, 503, "BUSINESS_OWNER_UNAVAILABLE");
                var name = await associations.FindNameAsync(invitation.TenantId, ct);
                if (message.LeaseUntil <= clock.GetUtcNow().AddSeconds(15))
                    return true;
                // The lookups above take time: the association may have withdrawn the invitation meanwhile.
                // The invitation id is the event id: a retry never creates a second notification.
                if (await StillOpenAsync(id, ct))
                    await sender.SendInAppAsync(new InAppNotice(invitation.InvitationId, "MEMBERSHIP_INVITATION", invitation.TenantId, "Lời mời gia nhập hiệp hội", Text(name, company.DisplayName, invitation.ExpiresAt), "MEMBERSHIP_INVITATION", invitation.InvitationId, recipients.Select(x => x.AccountId).Distinct().ToArray()), ct);
            }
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
            error = "INVALID_INVITATION_NOTICE";
            terminal = true;
        }
        catch (NotificationBrokerUnavailableException)
        {
            error = "NOTIFICATION_BROKER_UNAVAILABLE";
        }
        catch (Exception)
        {
            error = "MEMBERSHIP_NOTIFICATION_FAILED";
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

    /// <summary>Reads the invitation and its company from the database now, not what was loaded earlier.</summary>
    private async Task<bool> StillOpenAsync(Guid id, CancellationToken ct)
    {
        var invitation = await db.MembershipInvitations.AsNoTracking().SingleOrDefaultAsync(x => x.InvitationId == id, ct);
        return invitation is not null
            && MembershipInvitationRules.EffectiveStatus(invitation, clock.GetUtcNow()) == MembershipInvitationStatus.PENDING
            && await db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == invitation.CompanyId && x.Status == CompanyStatus.ACTIVE, ct);
    }

    private static string Text(string? association, string company, DateTimeOffset expiresAt)
    {
        var text = $"{association ?? "Một hiệp hội"} mời {company} tham gia. Hãy xem và phản hồi trước {MembershipNotifications.Display(expiresAt)}.";
        return new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
    }
}

public sealed class MembershipInvitationWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<MembershipInvitationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue<bool>("NotificationMembership:WorkerEnabled"))
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // A fresh scope also prevents failed EF state from leaking into the next attempt.
                for (var i = 0; i < 20; i++)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    if (!await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DispatchInvitationOutbox.DispatchInvitationOutboxCommand(), stoppingToken))
                        break;
                }
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Membership invitation outbox cycle failed; durable delivery will retry.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}
