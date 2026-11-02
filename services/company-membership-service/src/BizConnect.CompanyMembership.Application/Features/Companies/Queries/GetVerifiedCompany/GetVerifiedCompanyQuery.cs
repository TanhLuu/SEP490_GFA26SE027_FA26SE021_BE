using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;
public sealed record GetVerifiedCompanyQuery(Guid CompanyId) : IQuery<AdminCompanyDetail>;
