using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;

public sealed record GetPublicCompanyProfileQuery(Guid CompanyId) : IQuery<PublicProfile>;
