using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.GetCompanyInvitation;

public sealed record GetCompanyInvitationQuery(Guid CompanyId, Guid InvitationId) : IQuery<MembershipInvitationView>;
