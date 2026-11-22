using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;
public sealed record ListTenantApplicationsQuery(Guid TenantId, MembershipApplicationStatus? Status, string? Search, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipApplicationSummary>>;
