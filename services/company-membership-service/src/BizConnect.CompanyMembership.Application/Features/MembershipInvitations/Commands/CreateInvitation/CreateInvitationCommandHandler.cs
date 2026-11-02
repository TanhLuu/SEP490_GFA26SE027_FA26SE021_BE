using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;
public sealed class CreateInvitationCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipInvitationContext(store, actor, clock, applications, owners, delivery, queries, memberships, mediator), IRequestHandler<CreateInvitationCommand, MembershipInvitationView>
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
        var view = await store.SerializedAsync(invitationId, async () =>
        {
            var existing = await store.FindAsync<MembershipInvitation>(x => x.InvitationId == invitationId, ct);
            if (existing is not null)
            {
                Rules.Require(existing.TenantId == tenantId && existing.CompanyId == input.CompanyId && existing.InvitedByAccountId == actor.AccountId && existing.ExpiresAt == input.ExpiresAt?.ToUniversalTime(), 409, "INVITATION_REQUEST_ID_CONFLICT");
                return View(existing);
            }

            Rules.Require(input.CompanyId != Guid.Empty, 400, "INVALID_COMPANY_ID");
            var company = await CompanyAsync(input.CompanyId, ct);
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            Rules.Require((await owners.LookupAsync(tenantId, [company.CompanyId], ct)).Count > 0, 409, "BUSINESS_OWNER_REQUIRED");
            var now = clock.GetUtcNow();
            Rules.Require(input.ExpiresAt is null || input.ExpiresAt > now, 400, "INVALID_INVITATION_EXPIRY");
            var invitation = new MembershipInvitation
            {
                InvitationId = invitationId,
                TenantId = tenantId,
                CompanyId = input.CompanyId,
                ExpiresAt = input.ExpiresAt?.ToUniversalTime(),
                InvitedByAccountId = actor.AccountId,
                Status = MembershipInvitationStatus.PENDING,
                CreatedAt = now
            };
            store.Add(invitation);
            store.Add(new OutboxMessage { EventId = invitation.InvitationId, EventType = MembershipInvitationDelivery.EventType, AggregateType = "MembershipInvitation", AggregateId = invitation.InvitationId, PayloadVersion = 1, Payload = System.Text.Json.JsonSerializer.Serialize(new { invitationId = invitation.InvitationId, tenantId = invitation.TenantId }), OccurredAt = now, Status = OutboxStatus.PENDING });
            await store.SaveAsync(ct);
            return View(invitation);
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
