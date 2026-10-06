using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Queries.GetMembershipTag;

public sealed record GetMembershipTagQuery(Guid TenantId, Guid TagId) : IQuery<MembershipTag>;
