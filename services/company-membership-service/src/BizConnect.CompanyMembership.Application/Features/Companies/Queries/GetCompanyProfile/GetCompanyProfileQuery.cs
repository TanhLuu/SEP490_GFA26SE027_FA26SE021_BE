using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;
public sealed record GetCompanyProfileQuery(Guid CompanyId) : IQuery<OwnerProfile>;
