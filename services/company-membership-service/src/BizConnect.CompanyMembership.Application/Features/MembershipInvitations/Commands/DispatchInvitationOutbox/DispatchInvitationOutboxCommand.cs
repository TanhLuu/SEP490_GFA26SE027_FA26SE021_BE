using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DispatchInvitationOutbox;
public sealed record DispatchInvitationOutboxCommand : IRequest<bool>;
