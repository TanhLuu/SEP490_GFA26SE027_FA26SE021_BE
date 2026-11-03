using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;
public sealed record CreateInvitationCommand(Guid TenantId, InvitationCreateInput Input) : ICommand<MembershipInvitationView>, ITenantMutation;
