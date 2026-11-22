using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;
public sealed record DeclineInvitationCommand(Guid CompanyId, Guid InvitationId) : ICommand<MembershipInvitationView>;
