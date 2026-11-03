using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;
public sealed record MembershipOwnerHistoryQuery(Guid company, Guid id) : IRequest<IReadOnlyList<MembershipHistory>>;
