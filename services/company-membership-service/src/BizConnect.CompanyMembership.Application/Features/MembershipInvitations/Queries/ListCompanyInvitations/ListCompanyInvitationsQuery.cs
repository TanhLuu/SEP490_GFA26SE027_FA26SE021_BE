using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;

public sealed record ListCompanyInvitationsQuery(Guid CompanyId, MembershipInvitationStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipInvitationView>>;
