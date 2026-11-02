using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
public sealed record TransitionMembershipCommand(Guid TenantId, Guid MembershipId, MembershipStatus Target, MembershipActionInput Input) : ICommand<Membership>, ITenantMutation;
