using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.GetTenantInvitation;

public sealed record GetTenantInvitationQuery(Guid TenantId, Guid InvitationId) : IQuery<MembershipInvitationView>;
