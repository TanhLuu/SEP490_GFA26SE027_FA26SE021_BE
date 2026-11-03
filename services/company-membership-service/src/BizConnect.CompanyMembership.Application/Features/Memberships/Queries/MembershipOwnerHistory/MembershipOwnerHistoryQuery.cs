using BizConnect.CompanyMembership.Application.Features.Memberships;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;
public sealed record MembershipOwnerHistoryQuery(Guid company, Guid id) : IRequest<IReadOnlyList<MembershipHistoryView>>;
