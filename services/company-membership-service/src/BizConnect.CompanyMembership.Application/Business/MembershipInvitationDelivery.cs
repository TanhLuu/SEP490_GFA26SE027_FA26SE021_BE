using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.Application.Business;
public interface IMembershipInvitationDelivery
{ Task DeliverAsync(Guid invitationId, CancellationToken ct); }
public interface IMembershipInvitationEmail
{ Task SendAsync(MembershipInvitation invitation, Company company, IReadOnlyList<CompanyOwnerRecipient> owners, CancellationToken ct); }
public static class MembershipInvitationDelivery
{ public const string EventType = "company.membership.invitation_email_requested.v1"; }
