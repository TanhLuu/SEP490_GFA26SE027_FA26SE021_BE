using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;

public sealed record CreateInvitationCommand(Guid TenantId, InvitationCreateInput Input) : ICommand<MembershipInvitationView>, ITenantMutation;
