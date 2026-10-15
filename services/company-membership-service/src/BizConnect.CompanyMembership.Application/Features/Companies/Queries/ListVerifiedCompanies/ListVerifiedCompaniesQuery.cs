using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;

public sealed record ListVerifiedCompaniesQuery(CompanyStatus? Status, string? Search, int PageNumber, int PageSize) : IQuery<AdminCompanyPage>;
