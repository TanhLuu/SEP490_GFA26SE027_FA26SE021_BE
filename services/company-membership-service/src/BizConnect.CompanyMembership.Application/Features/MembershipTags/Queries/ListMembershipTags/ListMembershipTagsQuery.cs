using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Queries.ListMembershipTags;

public sealed record ListMembershipTagsQuery(Guid TenantId, string? Search, ActiveStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipTag>>;
