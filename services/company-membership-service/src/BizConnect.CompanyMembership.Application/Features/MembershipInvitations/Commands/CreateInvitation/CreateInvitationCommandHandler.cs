using BizConnect.CompanyMembership.Domain.Rules;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;
public sealed class CreateInvitationCommandHandler(MembershipInvitationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery) : IRequestHandler<CreateInvitationCommand, MembershipInvitationView>
{
    public async Task<MembershipInvitationView> Handle(CreateInvitationCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var input = request.Input;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        Rules.Require(input.ClientRequestId != Guid.Empty, 400, "INVALID_CLIENT_REQUEST_ID");
        var idBytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"membership-invitation:{tenantId:D}:{actor.AccountId:D}:{input.ClientRequestId:D}"));
        var invitationId = input.ClientRequestId is null ? Guid.NewGuid() : new Guid(idBytes.AsSpan(0, 16));
        var view = await store.SerializedAsync(tenantId, async () =>
        {
            var existing = await store.FindAsync<MembershipInvitation>(x => x.InvitationId == invitationId, ct);
            if (existing is not null)
            {
                Rules.Require(existing.TenantId == tenantId && existing.CompanyId == input.CompanyId && existing.InvitedByAccountId == actor.AccountId && (input.ExpiresAt is null || existing.ExpiresAt == input.ExpiresAt.Value.ToUniversalTime()), 409, "INVITATION_REQUEST_ID_CONFLICT");
                return actions.View(existing);
            }

            Rules.Require(input.CompanyId != Guid.Empty, 400, "INVALID_COMPANY_ID");
            var company = await actions.CompanyAsync(input.CompanyId, ct);
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            await actions.EnsureInvitableAsync(tenantId, company.CompanyId, ct);
            Rules.Require((await owners.LookupAsync(tenantId, [company.CompanyId], ct)).Count > 0, 409, "BUSINESS_OWNER_REQUIRED");
            var now = clock.GetUtcNow();
            var latest = MembershipInvitationRules.LatestDeadline(now);
            var expiresAt = input.ExpiresAt?.ToUniversalTime() ?? latest;
            Rules.Require(expiresAt > now, 400, "INVALID_INVITATION_EXPIRY");
            Rules.Require(expiresAt <= latest, 400, "INVITATION_EXPIRY_TOO_LONG");
            var invitation = new MembershipInvitation
            {
                InvitationId = invitationId,
                TenantId = tenantId,
                CompanyId = input.CompanyId,
                ExpiresAt = expiresAt,
                InvitedByAccountId = actor.AccountId,
                Status = MembershipInvitationStatus.PENDING,
                CreatedAt = now
            };
            store.Add(invitation);
            store.Add(new OutboxMessage { EventId = invitation.InvitationId, EventType = MembershipInvitationDelivery.EventType, AggregateType = "MembershipInvitation", AggregateId = invitation.InvitationId, PayloadVersion = 1, Payload = System.Text.Json.JsonSerializer.Serialize(new { invitationId = invitation.InvitationId, tenantId = invitation.TenantId }), OccurredAt = now, Status = OutboxStatus.PENDING });
            await store.SaveAsync(ct);
            return actions.View(invitation);
        }, ct);
        // Invitation is durable before any delivery. Failed delivery leaves it discoverable.
        try
        {
            await delivery.DeliverAsync(view.Invitation.InvitationId, ct);
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        { /* Durable outbox retains the delivery intent; never roll back invitation. */
        }

        return view;
    }
}
