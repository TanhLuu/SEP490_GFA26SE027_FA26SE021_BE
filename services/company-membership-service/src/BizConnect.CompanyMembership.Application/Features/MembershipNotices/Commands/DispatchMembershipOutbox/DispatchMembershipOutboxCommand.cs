using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.DispatchMembershipOutbox;
public sealed record DispatchMembershipOutboxCommand : IRequest<bool>;
