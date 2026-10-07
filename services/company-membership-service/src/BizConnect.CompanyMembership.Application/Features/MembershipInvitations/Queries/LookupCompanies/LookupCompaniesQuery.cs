using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;

public sealed record LookupCompaniesQuery(Guid TenantId, string? Search, int PageNumber, int PageSize) : IQuery<MembershipPage<CompanyLookupItem>>;
