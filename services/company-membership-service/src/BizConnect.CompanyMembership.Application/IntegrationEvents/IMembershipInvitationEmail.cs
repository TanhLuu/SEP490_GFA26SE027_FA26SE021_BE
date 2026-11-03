using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface IMembershipInvitationEmail
{
    Task SendAsync(MembershipInvitation invitation, Company company, IReadOnlyList<CompanyOwnerRecipient> owners, CancellationToken ct);
}
