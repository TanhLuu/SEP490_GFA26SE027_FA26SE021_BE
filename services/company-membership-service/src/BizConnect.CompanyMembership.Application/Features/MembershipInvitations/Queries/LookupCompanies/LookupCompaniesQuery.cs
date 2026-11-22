using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;
public sealed record LookupCompaniesQuery(Guid TenantId, string? Search, int PageNumber, int PageSize) : IQuery<MembershipPage<CompanyLookupItem>>;
