using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface IMembershipInvitationDelivery
{
    Task DeliverAsync(Guid invitationId, CancellationToken ct);
}
