using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations;
public sealed record ListTenantInvitationsQuery(Guid TenantId, MembershipInvitationStatus? Status, int PageNumber, int PageSize, string? Search = null) : IQuery<MembershipPage<MembershipInvitationView>>;
