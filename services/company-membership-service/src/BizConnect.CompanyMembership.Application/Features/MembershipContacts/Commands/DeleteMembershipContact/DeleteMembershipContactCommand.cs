using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipContacts.Commands.DeleteMembershipContact;

public sealed record DeleteMembershipContactCommand(Guid TenantId, Guid MembershipId, Guid ContactId, VersionCommand Input) : ICommand<Unit>;
