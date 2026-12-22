using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public static class MembershipInvitationDelivery
{
    /// <summary>The invitation is told in the app. The name still says "email" so that messages already queued keep working.</summary>
    public const string EventType = "company.membership.invitation_email_requested.v1";
}
