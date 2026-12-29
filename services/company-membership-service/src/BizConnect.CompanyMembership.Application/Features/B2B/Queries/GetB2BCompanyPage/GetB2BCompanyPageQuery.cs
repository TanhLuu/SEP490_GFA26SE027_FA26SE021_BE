using MediatR;

using BizConnect.CompanyMembership.Application.Features.B2B;
namespace BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanyPage;
/// <param name="TenantId">Only companies with a membership in this association; null for every company.</param>
public sealed record GetB2BCompanyPageQuery(Guid? After, int Size, Guid? TenantId = null) : IRequest<IReadOnlyList<B2BCompanySnapshot>>;
