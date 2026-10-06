using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipContacts.Queries.ListMembershipContacts;

public sealed record ListMembershipContactsQuery(Guid TenantId, Guid MembershipId) : IQuery<IReadOnlyList<MembershipContact>>;
