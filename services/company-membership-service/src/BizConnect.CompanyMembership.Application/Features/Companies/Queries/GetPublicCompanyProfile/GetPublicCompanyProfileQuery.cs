using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;
public sealed record GetPublicCompanyProfileQuery(Guid CompanyId) : IQuery<PublicProfile>;
