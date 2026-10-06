using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipContacts.Queries.GetMembershipContact;

public sealed record GetMembershipContactQuery(Guid TenantId, Guid MembershipId, Guid ContactId) : IQuery<MembershipContact>;
