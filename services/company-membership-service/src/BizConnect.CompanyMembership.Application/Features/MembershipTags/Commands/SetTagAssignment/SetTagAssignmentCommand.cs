using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Commands.SetTagAssignment;

public sealed record SetTagAssignmentCommand(Guid TenantId, Guid MembershipId, Guid TagId, bool Assign, VersionCommand Input) : ICommand<Unit>;
