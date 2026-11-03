using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;
public sealed record AcceptInvitationCommand(Guid CompanyId, Guid InvitationId) : ICommand<InvitationAcceptanceView>;
