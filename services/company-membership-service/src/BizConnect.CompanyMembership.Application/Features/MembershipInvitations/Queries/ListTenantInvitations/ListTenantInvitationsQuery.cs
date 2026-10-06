using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations;

public sealed record ListTenantInvitationsQuery(Guid TenantId, MembershipInvitationStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipInvitationView>>;
