using MediatR;

using BizConnect.CompanyMembership.Application.Features.B2B;
namespace BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanyPage;
public sealed record GetB2BCompanyPageQuery(Guid? After, int Size) : IRequest<IReadOnlyList<B2BCompanySnapshot>>;
