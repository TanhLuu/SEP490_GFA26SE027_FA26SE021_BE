using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListProfileChanges;
public sealed record ListProfileChangesQuery(Guid CompanyId, bool Admin) : IRequest<IReadOnlyList<ProfileChangeView>>;
