using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;
public sealed record ListVerifiedCompaniesQuery(CompanyStatus? Status, string? Search, int PageNumber, int PageSize) : IQuery<AdminCompanyPage>;
