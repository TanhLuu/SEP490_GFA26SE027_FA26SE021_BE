using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;
public sealed record GetVerifiedCompanyQuery(Guid CompanyId) : IQuery<AdminCompanyDetail>;
