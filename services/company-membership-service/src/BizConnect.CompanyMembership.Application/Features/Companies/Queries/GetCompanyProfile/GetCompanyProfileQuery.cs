using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;

public sealed record GetCompanyProfileQuery(Guid CompanyId) : IQuery<OwnerProfile>;
