using MediatR;

using BizConnect.CompanyMembership.Application.Features.PublicLanding;
namespace BizConnect.CompanyMembership.Application.Features.PublicLanding.Queries.GetPublicLanding;
public sealed record GetPublicLandingQuery(Guid TenantId, int FeaturedLimit) : IRequest<PublicLandingView>;
