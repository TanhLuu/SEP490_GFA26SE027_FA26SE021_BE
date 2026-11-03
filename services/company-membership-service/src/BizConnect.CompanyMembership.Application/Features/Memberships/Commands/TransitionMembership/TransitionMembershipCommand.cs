using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
public sealed record TransitionMembershipCommand(Guid TenantId, Guid MembershipId, MembershipStatus Target, MembershipActionInput Input) : ICommand<MembershipView>, ITenantMutation;
