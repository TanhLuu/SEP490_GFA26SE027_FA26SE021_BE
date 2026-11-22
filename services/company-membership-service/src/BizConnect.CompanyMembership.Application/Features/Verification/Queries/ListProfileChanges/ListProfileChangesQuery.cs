using MediatR;

using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListProfileChanges;
public sealed record ListProfileChangesQuery(Guid CompanyId, bool Admin) : IRequest<IReadOnlyList<ProfileChangeView>>;
