using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyContacts;

public sealed record ListCompanyContactsQuery(Guid CompanyId, Guid MembershipId) : IQuery<IReadOnlyList<MembershipContact>>;
