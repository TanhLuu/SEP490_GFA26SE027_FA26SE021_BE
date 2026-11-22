using MediatR;

using BizConnect.CompanyMembership.Application.Features.B2B;
namespace BizConnect.CompanyMembership.Application.Features.B2B.Queries.GetB2BCompanySnapshot;
public sealed record GetB2BCompanySnapshotQuery(Guid CompanyId) : IRequest<B2BCompanySnapshot>;
