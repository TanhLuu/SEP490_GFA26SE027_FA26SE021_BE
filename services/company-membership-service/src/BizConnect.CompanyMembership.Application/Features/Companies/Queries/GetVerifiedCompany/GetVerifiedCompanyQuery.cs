using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;

public sealed record GetVerifiedCompanyQuery(Guid CompanyId) : IQuery<AdminCompanyDetail>;
