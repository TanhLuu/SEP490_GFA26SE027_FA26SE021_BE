using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;
public sealed record ListCompanyInvitationsQuery(Guid CompanyId, MembershipInvitationStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipInvitationView>>;
