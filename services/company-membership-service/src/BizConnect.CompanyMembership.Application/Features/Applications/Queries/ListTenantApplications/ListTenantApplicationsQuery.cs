using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;

public sealed record ListTenantApplicationsQuery(Guid TenantId, MembershipApplicationStatus? Status, Guid? CompanyId, string? Search, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipApplication>>;
