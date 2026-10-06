using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipContacts.Commands.SaveMembershipContact;

public sealed record SaveMembershipContactCommand(Guid TenantId, Guid MembershipId, Guid? ContactId, MembershipContactInput Input) : ICommand<MembershipContact>;
