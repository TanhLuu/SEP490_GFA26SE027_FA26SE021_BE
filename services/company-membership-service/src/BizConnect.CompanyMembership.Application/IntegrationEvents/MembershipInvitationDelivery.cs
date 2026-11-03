using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public static class MembershipInvitationDelivery
{
    public const string EventType = "company.membership.invitation_email_requested.v1";
}
